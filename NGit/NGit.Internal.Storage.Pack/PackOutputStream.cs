/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using CancellableDigestOutputStream = NGit.Internal.Storage.Io.CancellableDigestOutputStream;
using Constants = NGit.Constants;
using NB = NGit.Util.NB;
using ProgressMonitor = NGit.ProgressMonitor;

/// <summary>
/// Custom output stream to support
/// <see cref="PackWriter"/>.
/// </summary>
public sealed class PackOutputStream : CancellableDigestOutputStream {
	private readonly PackWriter packWriter;

	private readonly byte[] headerBuffer = new byte[32];

	private readonly byte[] copyBuffer = new byte[64 << 10];

	private bool ofsDelta;

	/// <summary>Initialize a pack output stream.</summary>
	/// <param name="writeMonitor">monitor to update on object output progress.</param>
	/// <param name="out">target stream to receive all object contents.</param>
	/// <param name="pw">packer that is going to perform the output.</param>
	/// <remarks>
	/// This constructor is exposed to support debugging the JGit library only.
	/// Application or storage level code should not create a PackOutputStream,
	/// instead use <see cref="PackWriter"/>,
	/// and let the writer create the stream.
	/// </remarks>
	public PackOutputStream(ProgressMonitor writeMonitor, OutputStream @out, PackWriter pw) : base(writeMonitor, @out) {
		this.packWriter = pw;
	}

	internal void WriteFileHeader(int version, long objectCount) {
		JavaSystem.Arraycopy(Constants.PACK_SIGNATURE, 0, headerBuffer, 0, 4);
		NB.EncodeInt32(headerBuffer, 4, version);
		NB.EncodeInt32(headerBuffer, 8, (int)objectCount);
		Write(headerBuffer, 0, 12);
		ofsDelta = packWriter.IsDeltaBaseAsOffset;
	}

	/// <summary>
	/// Write one object.
	///
	/// If the object was already written, this method does nothing and returns
	/// quickly. This case occurs whenever an object was written out of order in
	/// order to ensure the delta base occurred before the object that needs it.
	/// </summary>
	/// <param name="otp">the object to write.</param>
	/// <exception cref="System.IO.IOException">
	/// the object cannot be read from the object reader, or the
	///             output stream is no longer accepting output. Caller must
	///             examine the type of exception and possibly its message to
	///             distinguish between these cases.
	/// </exception>
	public void WriteObject(ObjectToPack otp) {
		packWriter.WriteObject(this, otp);
	}

	/// <summary>Commits the object header onto the stream.</summary>
	/// <param name="otp">the object to pack. Header information is obtained.</param>
	/// <param name="rawLength">
	/// number of bytes of the inflated content. For an object that is
	///            in whole object format, this is the same as the object size.
	///            For an object that is in a delta format, this is the size of
	///            the inflated delta instruction stream.
	/// </param>
	/// <exception cref="System.IO.IOException">the underlying stream refused to accept the header.</exception>
	/// <remarks>
	/// Once the header has been written, the object representation must be fully
	/// output, or packing must abort abnormally.
	/// </remarks>
	public void WriteHeader(ObjectToPack otp, long rawLength) {
		ObjectToPack b = otp.DeltaBase;
		if (b != null && (b.IsWritten & ofsDelta)) {
			// Non-short-circuit logic is intentional
			int n = ObjectHeader(rawLength, Constants.OBJ_OFS_DELTA, headerBuffer);
			n = OfsDelta(Length() - b.Offset, headerBuffer, n);
			Write(headerBuffer, 0, n);
		}
		else if (otp.IsDeltaRepresentation) {
			int n = ObjectHeader(rawLength, Constants.OBJ_REF_DELTA, headerBuffer);
			otp.DeltaBaseId.CopyRawTo(headerBuffer, n);
			Write(headerBuffer, 0, n + 20);
		}
		else {
			int n = ObjectHeader(rawLength, otp.Type, headerBuffer);
			Write(headerBuffer, 0, n);
		}
	}

	private static int ObjectHeader(long len, int type, byte[] buf) {
		byte b = (byte)((type << 4) | (len & 0x0F));
		int n = 0;
		for (len >>>= 4; len != 0; len >>>= 7) {
			buf[n++] = (byte)(0x80 | (sbyte)b);
			b = (byte)(len & 0x7F);
		}
		buf[n++] = b;
		return n;
	}

	private static int OfsDelta(long diff, byte[] buf, int p) {
		p += OfsDeltaVarIntLength(diff);
		int n = p;
		buf[--n] = (byte)(diff & 0x7F);
		while ((diff >>>= 7) != 0) {
			buf[--n] = (byte)(0x80 | (--diff & 0x7F));
		}
		return p;
	}

	private static int OfsDeltaVarIntLength(long v) {
		int n = 1;
		for (; (v >>>= 7) != 0; n++) {
			--v;
		}
		return n;
	}

	/// <summary>Get a temporary buffer writers can use to copy data with.</summary>
	/// <value>a temporary buffer writers can use to copy data with.</value>
	public byte[] CopyBuffer => copyBuffer;

	internal void EndObject() {
		WriteMonitor.Update(1);
	}
}
