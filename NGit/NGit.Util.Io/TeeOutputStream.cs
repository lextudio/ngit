/*
 * Copyright (C) 2020, Michael Dardis. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;

/// <summary>An output stream that writes all data to two streams.</summary>
public class TeeOutputStream : OutputStream {
	private readonly OutputStream stream1;

	private readonly OutputStream stream2;

	/// <summary>Initialize a tee output stream.</summary>
	/// <param name="stream1">first output stream</param>
	/// <param name="stream2">second output stream</param>
	public TeeOutputStream(OutputStream stream1, OutputStream stream2) {
		this.stream1 = stream1;
		this.stream2 = stream2;
	}

	public override void Write(byte[] buf) {
		this.stream1.Write(buf);
		this.stream2.Write(buf);
	}

	public override void Write(byte[] buf, int off, int len) {
		this.stream1.Write(buf, off, len);
		this.stream2.Write(buf, off, len);
	}

	public override void Write(int b) {
		this.stream1.Write(b);
		this.stream2.Write(b);
	}

	public override void Flush() {
		this.stream1.Flush();
		this.stream2.Flush();
	}

	public override void Close() {
		try {
			this.stream1.Close();
		}
		finally {
			this.stream2.Close();
		}
	}
}
