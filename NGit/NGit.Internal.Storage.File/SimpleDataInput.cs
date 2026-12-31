/*
 * Copyright (C) 2012, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using IO = NGit.Util.IO;
using NB = NGit.Util.NB;

/// <summary>
/// An implementation of DataInput that only handles readInt() and readLong()
/// using the Git conversion utilities for network byte order handling. This is
/// needed to read <c>com.googlecode.javaewah.EWAHCompressedBitmap</c>s.
/// </summary>
internal class SimpleDataInput : DataInput {
	private readonly InputStream fd;

	private readonly byte[] buf = new byte[8];

	internal SimpleDataInput(InputStream fd) {
		this.fd = fd;
	}

	public virtual int ReadInt() {
		ReadFully(buf, 0, 4);
		return NB.DecodeInt32(buf, 0);
	}

	public virtual long ReadLong() {
		ReadFully(buf, 0, 8);
		return NB.DecodeInt64(buf, 0);
	}

	/// <summary>Read unsigned int</summary>
	/// <returns>a long.</returns>
	/// <exception cref="System.IO.IOException">if any.</exception>
	public virtual long ReadUnsignedInt() {
		ReadFully(buf, 0, 4);
		return NB.DecodeUInt32(buf, 0);
	}

	public virtual void ReadFully(byte[] b) {
		ReadFully(b, 0, b.Length);
	}

	public virtual void ReadFully(byte[] b, int off, int len) {
		IO.ReadFully(fd, b, off, len);
	}

	public virtual int SkipBytes(int n) {
		throw new System.NotSupportedException();
	}

	public virtual bool ReadBoolean() {
		throw new System.NotSupportedException();
	}

	public virtual byte ReadByte() {
		throw new System.NotSupportedException();
	}

	public virtual int ReadUnsignedByte() {
		throw new System.NotSupportedException();
	}

	public virtual short ReadShort() {
		throw new System.NotSupportedException();
	}

	public virtual int ReadUnsignedShort() {
		throw new System.NotSupportedException();
	}

	public virtual char ReadChar() {
		throw new System.NotSupportedException();
	}

	public virtual float ReadFloat() {
		throw new System.NotSupportedException();
	}

	public virtual double ReadDouble() {
		throw new System.NotSupportedException();
	}

	public virtual string ReadLine() {
		throw new System.NotSupportedException();
	}

	public virtual string ReadUTF() {
		throw new System.NotSupportedException();
	}
}
