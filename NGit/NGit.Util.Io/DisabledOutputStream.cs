/*
 * Copyright (C) 2009-2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>An OutputStream which always throws IllegalStateExeption during write.</summary>
public sealed class DisabledOutputStream : OutputStream {
	/// <summary>The canonical instance which always throws IllegalStateException.</summary>
	[Sharpen.JavaName("INSTANCE")] public static readonly DisabledOutputStream Instance = new DisabledOutputStream();

	private DisabledOutputStream() {
		// Do nothing, but we want to hide our constructor to prevent
		// more than one instance from being created.
	}

	public override void Write(int b) {
		// We shouldn't be writing output at this stage, there
		// is nobody listening to us.
		//
		throw new System.InvalidOperationException(JGitText.Get().writingNotPermitted);
	}
}
