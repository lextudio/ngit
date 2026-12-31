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
using NB = NGit.Util.NB;

/// <summary>
/// An implementation of <c>DataOutput</c> that only handles
/// <c>writeInt(int)</c> and <c>writeLong(long)</c> using the Git conversion
/// utilities for network byte order handling. This is needed to write
/// <c>com.googlecode.javaewah.EWAHCompressedBitmap</c>s.
/// </summary>
internal class SimpleDataOutput : DataOutput {
	private readonly OutputStream fd;

	private readonly byte[] buf = new byte[8];

	internal SimpleDataOutput(OutputStream fd) {
		this.fd = fd;
	}

	public virtual void WriteShort(int v) {
		NB.EncodeInt16(buf, 0, v);
		fd.Write(buf, 0, 2);
	}

	public virtual void WriteInt(int v) {
		NB.EncodeInt32(buf, 0, v);
		fd.Write(buf, 0, 4);
	}

	public virtual void WriteLong(long v) {
		NB.EncodeInt64(buf, 0, v);
		fd.Write(buf, 0, 8);
	}

	public virtual void Write(int b) {
		throw new System.NotSupportedException();
	}

	public virtual void Write(byte[] b) {
		throw new System.NotSupportedException();
	}

	public virtual void Write(byte[] b, int off, int len) {
		throw new System.NotSupportedException();
	}

	public virtual void WriteBoolean(bool v) {
		throw new System.NotSupportedException();
	}

	public virtual void WriteByte(int v) {
		throw new System.NotSupportedException();
	}

	public virtual void WriteChar(int v) {
		throw new System.NotSupportedException();
	}

	public virtual void WriteFloat(float v) {
		throw new System.NotSupportedException();
	}

	public virtual void WriteDouble(double v) {
		throw new System.NotSupportedException();
	}

	public virtual void WriteBytes(string s) {
		throw new System.NotSupportedException();
	}

	public virtual void WriteChars(string s) {
		throw new System.NotSupportedException();
	}

	public virtual void WriteUTF(string s) {
		throw new System.NotSupportedException();
	}
}
