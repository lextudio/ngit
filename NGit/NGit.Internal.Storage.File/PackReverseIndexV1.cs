/*
 * Copyright (C) 2022, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using Hex = NGit.Util.Hex;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackMismatchException = NGit.Errors.PackMismatchException;

/// <summary>Reverse index for forward pack index which is parsed from a version 1 file.</summary>
/// <remarks>
/// The file format is specified at
/// https://git-scm.com/docs/pack-format#_pack_rev_files_have_the_format.
/// </remarks>
internal sealed class PackReverseIndexV1 : PackReverseIndex {
	[Sharpen.JavaName("OID_VERSION_SHA1")] internal const int OidVersionSha1 = 1;

	[Sharpen.JavaName("OID_VERSION_SHA256")] internal const int OidVersionSha256 = 2;

	[Sharpen.JavaName("SHA1_BYTES")] private const int Sha1Bytes = Constants.ObjectIdLength;

	private readonly DigestInputStream inputStream;

	private readonly DataInput dataIn;

	/// <summary>
	/// A lazy supplier for the corresponding PackIndex. The PackIndex is not
	/// needed during instantiation and parsing, only later when querying the
	/// reverse index. Allow lazy loading so that the parsing of the forward and
	/// reverse indices could happen in parallel.
	/// </summary>
	private readonly PackBitmapIndex.SupplierWithIOException<global::NGit.Internal.Storage.File.PackIndex> packIndexSupplier;

	private int objectCount;

	private byte[] packChecksum;

	private int[] indexPositionsSortedByOffset;

	private global::NGit.Internal.Storage.File.PackIndex packIndex;

	internal PackReverseIndexV1(DigestInputStream inputStream, long objectCount, PackBitmapIndex.SupplierWithIOException<global::NGit.Internal.Storage.File.PackIndex> packIndexSupplier) {
		try {
			this.objectCount = JavaMath.ToIntExact(objectCount);
		}
		catch (System.ArithmeticException e) {
			throw new System.ArgumentException(JGitText.Get().hugeIndexesAreNotSupportedByJgitYet, e);
		}
		this.inputStream = inputStream;
		dataIn = new SimpleDataInput(inputStream);
		int oid_version = dataIn.ReadInt();
		switch (oid_version) {
		case OidVersionSha1:
			// JGit Pack only supports AnyObjectId, which represents SHA1.
			break;
		case OidVersionSha256:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unsupportedObjectIdVersion, "SHA256"));
		//$NON-NLS-1$
		default:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unsupportedObjectIdVersion, Strings.ValueOf(oid_version)));
		}
		indexPositionsSortedByOffset = new int[this.objectCount];
		this.packIndexSupplier = packIndexSupplier;
		ParseBody();
		ParseChecksums();
	}

	public void VerifyPackChecksum(string packFilePath) {
		if (!Arrays.Equals(packChecksum, PackIndex.Checksum)) {
			throw new PackMismatchException(MessageFormat.Format(JGitText.Get().packChecksumMismatch, packFilePath, PackExt.Index.Extension, Hex.ToHexString(PackIndex.Checksum), PackExt.ReverseIndex.Extension, Hex.ToHexString(packChecksum)));
		}
	}

	private void ParseBody() {
		for (int i = 0; i < objectCount; i++) {
			indexPositionsSortedByOffset[i] = dataIn.ReadInt();
		}
	}

	private void ParseChecksums() {
		packChecksum = new byte[Sha1Bytes];
		IO.ReadFully(inputStream, packChecksum);
		// Take digest before reading the self checksum changes it.
		byte[] observedSelfChecksum = inputStream.GetMessageDigest().Digest();
		byte[] readSelfChecksum = new byte[Sha1Bytes];
		IO.ReadFully(inputStream, readSelfChecksum);
		if (!Arrays.Equals(readSelfChecksum, observedSelfChecksum)) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().corruptReverseIndexChecksumIncorrect, Hex.ToHexString(readSelfChecksum), Hex.ToHexString(observedSelfChecksum)));
		}
	}

	public ObjectId FindObject(long offset) {
		int reversePosition = FindPosition(offset);
		if (reversePosition < 0) {
			return null;
		}
		int forwardPosition = FindForwardPositionByReversePosition(reversePosition);
		return PackIndex.GetObjectId(forwardPosition);
	}

	public long FindNextOffset(long offset, long maxOffset) {
		int position = FindPosition(offset);
		if (position < 0) {
			throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().cantFindObjectInReversePackIndexForTheSpecifiedOffset, Long.ValueOf(offset)));
		}
		if (position + 1 == objectCount) {
			return maxOffset;
		}
		return FindOffsetByReversePosition(position + 1);
	}

	public int FindPosition(long offset) {
		return BinarySearchByOffset(offset);
	}

	public ObjectId FindObjectByPosition(int position) {
		return PackIndex.GetObjectId(FindForwardPositionByReversePosition(position));
	}

	private long FindOffsetByReversePosition(int position) {
		return PackIndex.GetOffset(FindForwardPositionByReversePosition(position));
	}

	private int FindForwardPositionByReversePosition(int reversePosition) {
		System.Diagnostics.Debug.Assert((reversePosition >= 0));
		System.Diagnostics.Debug.Assert((reversePosition < indexPositionsSortedByOffset.Length));
		return indexPositionsSortedByOffset[reversePosition];
	}

	private int BinarySearchByOffset(long wantedOffset) {
		int low = 0;
		int high = objectCount - 1;
		while (low <= high) {
			int mid = (low + high) >>> 1;
			long offsetAtMid = FindOffsetByReversePosition(mid);
			if (offsetAtMid == wantedOffset) {
				return mid;
			}
			else if (offsetAtMid > wantedOffset) {
				high = mid - 1;
			}
			else {
				low = mid + 1;
			}
		}
		return -1;
	}

	private global::NGit.Internal.Storage.File.PackIndex PackIndex {
		get {
			if (packIndex == null) {
				try {
					packIndex = packIndexSupplier.Get();
				}
				catch (System.IO.IOException e) {
					throw new UncheckedIOException(e);
				}
			}
			return packIndex;
		}
	}
}
