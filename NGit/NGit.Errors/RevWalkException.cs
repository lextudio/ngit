/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Indicates a checked exception was thrown inside of
/// <see cref="RevWalk"/>.
/// </summary>
/// <remarks>
/// Usually this exception is thrown from the Iterator created around a RevWalk
/// instance, as the Iterator API does not allow checked exceptions to be thrown
/// from hasNext() or next(). The <c>java.lang.Exception.getCause()</c> of this
/// exception is the original checked exception that we really wanted to throw
/// back to the application for handling and recovery.
/// </remarks>
public class RevWalkException : Sharpen.RuntimeException {
	/// <summary>Create a new walk exception an original cause.</summary>
	/// <param name="cause">the checked exception that describes why the walk failed.</param>
	public RevWalkException(System.Exception cause) : base(JGitText.Get().walkFailure, cause) {
	}
}
