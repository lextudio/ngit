/*
 * Copyright (C) 2009, Google Inc. and others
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

/// <summary>Thrown when a Pack previously failed and is known to be unusable</summary>
public class PackInvalidException : System.IO.IOException {
	/// <summary>Construct a pack invalid error with cause.</summary>
	/// <param name="path">path of the invalid pack file.</param>
	/// <param name="cause">cause of the pack file becoming invalid.</param>
	public PackInvalidException(File path, System.Exception cause) : this(path.GetAbsolutePath(), cause) {
	}

	/// <summary>Construct a pack invalid error with cause.</summary>
	/// <param name="path">path of the invalid pack file.</param>
	/// <param name="cause">cause of the pack file becoming invalid.</param>
	public PackInvalidException(string path, System.Exception cause) : base(MessageFormat.Format(JGitText.Get().packFileInvalid, path), cause) {
	}
}
