/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Signing.Ssh;

using Sharpen;
using BufferUtils = SshdSharp.Common.Util.Buffer.BufferUtils;
using ByteArrayBuffer = SshdSharp.Common.Util.Buffer.ByteArrayBuffer;
using IO = NGit.Util.IO;
using IOpenSshCertificate = SshdSharp.Common.Config.Keys.IOpenSshCertificate;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;
using StringUtils = NGit.Util.StringUtils;

/// <summary>An implementation of OpenSSH binary format key revocation lists (KRLs).</summary>
/// <seealso href="https://github.com/openssh/openssh-portable/blob/master/PROTOCOL.krl"/>
internal class OpenSshBinaryKrl {
	/// <summary>The "magic" bytes at the start of an OpenSSH binary KRL.</summary>
	[Sharpen.JavaName("MAGIC")] internal static readonly byte[] Magic = new byte[] { unchecked((byte)('S')), unchecked((byte)('S')), unchecked((byte)('H')), unchecked((byte)('K')), unchecked((byte)('R')), unchecked((byte)('L')), unchecked((byte)('\n')), 0 };

	[Sharpen.JavaName("FORMAT_VERSION")] private const int FormatVersion = 1;

	[Sharpen.JavaName("SECTION_CERTIFICATES")] private const int SectionCertificates = 1;

	[Sharpen.JavaName("SECTION_KEY")] private const int SectionKey = 2;

	[Sharpen.JavaName("SECTION_SHA1")] private const int SectionSha1 = 3;

	[Sharpen.JavaName("SECTION_SIGNATURE")] private const int SectionSignature = 4;

	// Skipped
	[Sharpen.JavaName("SECTION_SHA256")] private const int SectionSha256 = 5;

	[Sharpen.JavaName("SECTION_EXTENSION")] private const int SectionExtension = 255;

	// Skipped
	// Certificates
	[Sharpen.JavaName("CERT_SERIAL_LIST")] private const int CertSerialList = 0x20;

	[Sharpen.JavaName("CERT_SERIAL_RANGES")] private const int CertSerialRanges = 0x21;

	[Sharpen.JavaName("CERT_SERIAL_BITS")] private const int CertSerialBits = 0x22;

	[Sharpen.JavaName("CERT_KEY_IDS")] private const int CertKeyIds = 0x23;

	[Sharpen.JavaName("CERT_EXTENSIONS")] private const int CertExtensions = 0x39;

	// Skipped
	private readonly Map<OpenSshBinaryKrl.Blob, OpenSshBinaryKrl.CertificateRevocation> certificates = new HashMap<OpenSshBinaryKrl.Blob, OpenSshBinaryKrl.CertificateRevocation>();

	internal class CertificateRevocation {
		internal readonly SerialRangeSet ranges = new SerialRangeSet();

		internal readonly Set<string> keyIds = new HashSet<string>();
	}

	// Plain keys
	/// <summary>
	/// A byte array that can be used as a key in a <c>Map</c> or <c>Set</c>.
	/// <c>equals(Object)</c> and <c>hashCode()</c> are based on the content.
	/// </summary>
	internal sealed class Blob {
		internal readonly byte[] blob;

		internal Blob(byte[] blob) {
			this.blob = blob;
		}

		public sealed override bool Equals(object any) {
			if ((object)this == (object)any) {
				return true;
			}
			if (any == null || !(any is OpenSshBinaryKrl.Blob)) {
				return false;
			}
			OpenSshBinaryKrl.Blob other = (OpenSshBinaryKrl.Blob)any;
			return Arrays.Equals(blob, other.blob);
		}

		public sealed override int GetHashCode() {
			return Arrays.HashCode(blob);
		}

		/// <returns>blob</returns>
		public byte[] DoBlob() {
			return blob;
		}

		public override string ToString() {
			return "Blob[" + "blob=" + Strings.Of(blob) + "]";
		}
	}

	private readonly Set<OpenSshBinaryKrl.Blob> blobs = new HashSet<OpenSshBinaryKrl.Blob>();

	private readonly Set<OpenSshBinaryKrl.Blob> sha1 = new HashSet<OpenSshBinaryKrl.Blob>();

	private readonly Set<OpenSshBinaryKrl.Blob> sha256 = new HashSet<OpenSshBinaryKrl.Blob>();

	private OpenSshBinaryKrl() {
		// No public instantiation, use load(InputStream, boolean) instead.
	}

	/// <summary>Tells whether the given key has been revoked.</summary>
	/// <param name="key"><c>PublicKey</c> to check</param>
	/// <returns><c>true</c> if the key was revoked, <c>false</c> otherwise</returns>
	internal virtual bool IsRevoked(PublicKey key) {
		if (key is IOpenSshCertificate certificate) {
			if (certificates.IsEmpty()) {
				return false;
			}
			// These apply to all certificates
			if (IsRevoked(certificate, certificates.Get(null))) {
				return true;
			}
			if (IsRevoked(certificate, certificates.Get(DoBlob(certificate.CaPubKey)))) {
				return true;
			}
			// Keys themselves are checked in OpenSshKrl.
			return false;
		}
		if (!blobs.IsEmpty() && blobs.Contains(DoBlob(key))) {
			return true;
		}
		if (!sha256.IsEmpty() && sha256.Contains(Hash("SHA256", key))) {
			//$NON-NLS-1$
			return true;
		}
		if (!sha1.IsEmpty() && sha1.Contains(Hash("SHA1", key))) {
			//$NON-NLS-1$
			return true;
		}
		return false;
	}

	private bool IsRevoked(IOpenSshCertificate certificate, OpenSshBinaryKrl.CertificateRevocation revocations) {
		if (revocations == null) {
			return false;
		}
		string id = certificate.Id;
		if (!StringUtils.IsEmptyOrNull(id) && revocations.keyIds.Contains(id)) {
			return true;
		}
		long serial = certificate.Serial;
		if (serial != 0 && revocations.ranges.Contains(serial)) {
			return true;
		}
		return false;
	}

	private OpenSshBinaryKrl.Blob DoBlob(PublicKey key) {
		ByteArrayBuffer buf = new ByteArrayBuffer();
		buf.PutRawPublicKey(key);
		return new OpenSshBinaryKrl.Blob(buf.CompactData);
	}

	private OpenSshBinaryKrl.Blob Hash(string algorithm, PublicKey key) {
		ByteArrayBuffer buf = new ByteArrayBuffer();
		buf.PutRawPublicKey(key);
		try {
			return new OpenSshBinaryKrl.Blob(MessageDigest.GetInstance(algorithm).Digest(buf.CompactData));
		}
		catch (NoSuchAlgorithmException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/// <summary>Loads a binary KRL from the given stream.</summary>
	/// <param name="in"><c>InputStream</c> to read from</param>
	/// <param name="magicSkipped">
	/// whether the <c>MAGIC</c> bytes at the beginning have already
	///            been skipped
	/// </param>
	/// <returns>a new <see cref="OpenSshBinaryKrl"/>.</returns>
	/// <exception cref="System.IO.IOException">if the stream cannot be read as an OpenSSH binary KRL</exception>
	internal static OpenSshBinaryKrl Load(InputStream @in, bool magicSkipped) {
		if (!magicSkipped) {
			byte[] magic = new byte[Magic.Length];
			IO.ReadFully(@in, magic);
			if (!Arrays.Equals(magic, Magic)) {
				throw new StreamCorruptedException(SshdText.Get().signKrlInvalidMagic);
			}
		}
		SkipHeader(@in);
		return Load(@in);
	}

	private static long GetUInt(InputStream @in) {
		byte[] buf = new byte[Integer.BYTES];
		IO.ReadFully(@in, buf);
		return BufferUtils.GetUInt(buf);
	}

	private static long GetLong(InputStream @in) {
		byte[] buf = new byte[Long.BYTES];
		IO.ReadFully(@in, buf);
		return BufferUtils.GetLong(buf, 0, Long.BYTES);
	}

	private static void SkipHeader(InputStream @in) {
		long version = GetUInt(@in);
		if (version != FormatVersion) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlInvalidVersion, Long.ValueOf(version)));
		}
		// krl_version, generated_date, flags (none defined in version 1)
		@in.Skip(24);
		@in.Skip(GetUInt(@in));
		// reserved
		@in.Skip(GetUInt(@in));
		// comment
	}

	private static OpenSshBinaryKrl Load(InputStream @in) {
		OpenSshBinaryKrl krl = new OpenSshBinaryKrl();
		for (; ; ) {
			int sectionType = @in.Read();
			if (sectionType < 0) {
				break;
				// EOF
			}
			switch (sectionType) {
			case SectionCertificates:
				ReadCertificates(krl.certificates, @in, GetUInt(@in));
				break;
			case SectionKey:
				ReadBlobs("explicit_keys", krl.blobs, @in, GetUInt(@in), 0);
				//$NON-NLS-1$
				break;
			case SectionSha1:
				ReadBlobs("fingerprint_sha1", krl.sha1, @in, GetUInt(@in), 20);
				//$NON-NLS-1$
				break;
			case SectionSignature:
				// Unsupported as of OpenSSH 9.4. It even refuses to load such
				// KRLs. Just skip it.
				@in.Skip(GetUInt(@in));
				break;
			case SectionSha256:
				ReadBlobs("fingerprint_sha256", krl.sha256, @in, GetUInt(@in), 32);
				break;
			case SectionExtension:
				// No extensions are defined for version 1 KRLs.
				@in.Skip(GetUInt(@in));
				break;
			default:
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlUnknownSection, Integer.ValueOf(sectionType)));
			}
		}
		return krl;
	}

	private static void ReadBlobs(string sectionName, Set<OpenSshBinaryKrl.Blob> blobs, InputStream @in, long sectionLength, long expectedBlobLength) {
		while (sectionLength >= Integer.BYTES) {
			// Read blobs.
			long blobLength = GetUInt(@in);
			sectionLength -= Integer.BYTES;
			if (blobLength > sectionLength) {
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlBlobLengthInvalid, sectionName, Long.ValueOf(blobLength)));
			}
			if (expectedBlobLength != 0 && blobLength != expectedBlobLength) {
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlBlobLengthInvalidExpected, sectionName, Long.ValueOf(blobLength), Long.ValueOf(expectedBlobLength)));
			}
			byte[] blob = new byte[(int)blobLength];
			IO.ReadFully(@in, blob);
			sectionLength -= blobLength;
			blobs.Add(new OpenSshBinaryKrl.Blob(blob));
		}
		if (sectionLength != 0) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlBlobLeftover, sectionName, Long.ValueOf(sectionLength)));
		}
	}

	private static void ReadCertificates(Map<OpenSshBinaryKrl.Blob, OpenSshBinaryKrl.CertificateRevocation> certs, InputStream @in, long sectionLength) {
		long keyLength = GetUInt(@in);
		sectionLength -= Integer.BYTES;
		if (keyLength > sectionLength) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlCaKeyLengthInvalid, Long.ValueOf(keyLength)));
		}
		OpenSshBinaryKrl.Blob key = null;
		if (keyLength > 0) {
			byte[] blob = new byte[(int)keyLength];
			IO.ReadFully(@in, blob);
			key = new OpenSshBinaryKrl.Blob(blob);
			sectionLength -= keyLength;
		}
		OpenSshBinaryKrl.CertificateRevocation rev = certs.ComputeIfAbsent(key, new FunctionLambda<OpenSshBinaryKrl.Blob, OpenSshBinaryKrl.CertificateRevocation>((_) => new OpenSshBinaryKrl.CertificateRevocation()));
		long reservedLength = GetUInt(@in);
		sectionLength -= Integer.BYTES;
		if (reservedLength > sectionLength) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlCaKeyLengthInvalid, Long.ValueOf(reservedLength)));
		}
		@in.Skip(reservedLength);
		sectionLength -= reservedLength;
		if (sectionLength == 0) {
			throw new StreamCorruptedException(SshdText.Get().signKrlNoCertificateSubsection);
		}
		while (sectionLength > 0) {
			int subSection = @in.Read();
			if (subSection < 0) {
				throw new System.IO.EndOfStreamException();
			}
			sectionLength--;
			if (sectionLength < Integer.BYTES) {
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlCertificateLeftover, Long.ValueOf(sectionLength)));
			}
			long subLength = GetUInt(@in);
			sectionLength -= Integer.BYTES;
			if (subLength > sectionLength) {
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlCertificateSubsectionLength, Long.ValueOf(subLength)));
			}
			if (subLength > 0) {
				switch (subSection) {
				case CertSerialList:
					ReadSerials(rev.ranges, @in, subLength, false);
					break;
				case CertSerialRanges:
					ReadSerials(rev.ranges, @in, subLength, true);
					break;
				case CertSerialBits:
					ReadSerialBitSet(rev.ranges, @in, subLength);
					break;
				case CertKeyIds:
					ReadIds(rev.keyIds, @in, subLength);
					break;
				case CertExtensions:
					@in.Skip(subLength);
					break;
				default:
					throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlUnknownSubsection, Long.ValueOf(subSection)));
				}
			}
			sectionLength -= subLength;
		}
	}

	private static void ReadSerials(SerialRangeSet set, InputStream @in, long length, bool ranges) {
		while (length >= Long.BYTES) {
			long a = GetLong(@in);
			length -= Long.BYTES;
			if (a == 0) {
				throw new StreamCorruptedException(SshdText.Get().signKrlSerialZero);
			}
			if (!ranges) {
				set.Add(a);
				continue;
			}
			if (length < Long.BYTES) {
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlShortRange, Long.ValueOf(length)));
			}
			long b = GetLong(@in);
			length -= Long.BYTES;
			if (Long.CompareUnsigned(a, b) > 0) {
				throw new StreamCorruptedException(SshdText.Get().signKrlEmptyRange);
			}
			set.Add(a, b);
		}
		if (length != 0) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlCertificateSubsectionLeftover, Long.ValueOf(length)));
		}
	}

	private static void ReadSerialBitSet(SerialRangeSet set, InputStream @in, long subLength) {
		while (subLength > 0) {
			if (subLength < Long.BYTES) {
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlCertificateSubsectionLeftover, Long.ValueOf(subLength)));
			}
			long @base = GetLong(@in);
			subLength -= Long.BYTES;
			if (subLength < Integer.BYTES) {
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlCertificateSubsectionLeftover, Long.ValueOf(subLength)));
			}
			long setLength = GetUInt(@in);
			subLength -= Integer.BYTES;
			if (setLength == 0 || setLength > subLength) {
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlInvalidBitSetLength, Long.ValueOf(setLength)));
			}
			// Now process the bits. Note that the mpint is stored MSB first.
			//
			// We set individual serial numbers (one for each set bit) and let
			// the SerialRangeSet take care of coalescing for successive runs
			// of set bits.
			int n = (int)setLength;
			for (int i = n - 1; i >= 0; i--) {
				int b = @in.Read();
				if (b < 0) {
					throw new System.IO.EndOfStreamException();
				}
				else if (b == 0) {
					// Stored as an mpint: may have leading zero bytes (actually
					// at most one; if the high bit of the first byte is set).
					continue;
				}
				for (int bit = 0, mask = 1; bit < Byte.SIZE; bit++, mask <<= 1) {
					if ((b & mask) != 0) {
						set.Add(@base + (i * Byte.SIZE) + bit);
					}
				}
			}
			subLength -= setLength;
		}
	}

	private static void ReadIds(Set<string> ids, InputStream @in, long subLength) {
		while (subLength >= Integer.BYTES) {
			long length = GetUInt(@in);
			subLength -= Integer.BYTES;
			if (length > subLength) {
				throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlInvalidKeyIdLength, Long.ValueOf(length)));
			}
			byte[] bytes = new byte[(int)length];
			IO.ReadFully(@in, bytes);
			ids.Add(Strings.New(bytes, StandardCharsets.UTF_8));
			subLength -= length;
		}
		if (subLength != 0) {
			throw new StreamCorruptedException(MessageFormat.Format(SshdText.Get().signKrlCertificateSubsectionLeftover, Long.ValueOf(subLength)));
		}
	}
}
