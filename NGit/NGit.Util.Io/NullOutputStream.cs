/*
 * Copyright (C) 2011, Stefan Lay <stefan.lay@.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;

/*
 * An OutputStream which ignores everything written to it.
 */
public class NullOutputStream : OutputStream {
	/* The canonical instance. */
	public static readonly NullOutputStream INSTANCE = new NullOutputStream();

	private NullOutputStream() {
		// Do nothing, but we want to hide our constructor to prevent
		// more than one instance from being created.
	}

	/* {@inheritDoc} */
	public override void Write(int b) {
		// Discard.
	}

	/* {@inheritDoc} */
	public override void Write(byte[] buf) {
		// Discard.
	}

	/* {@inheritDoc} */
	public override void Write(byte[] buf, int pos, int cnt) {
		// Discard.
	}
}
