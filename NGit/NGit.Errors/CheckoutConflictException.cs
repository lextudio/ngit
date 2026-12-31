/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006, Shawn O. Pearce <spearce@spearce.org> and others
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

/// <summary>Exception thrown if a conflict occurs during a merge checkout.</summary>
public class CheckoutConflictException : System.IO.IOException {
	private readonly string[] conflicting;

	/// <summary>Construct a CheckoutConflictException for the specified file</summary>
	/// <param name="file">relative path of a file</param>
	public CheckoutConflictException(string file) : base(MessageFormat.Format(JGitText.Get().checkoutConflictWithFile, file)) {
		conflicting = new string[] { file };
	}

	/// <summary>Construct a CheckoutConflictException for the specified set of files</summary>
	/// <param name="files">an array of relative file paths</param>
	public CheckoutConflictException(string[] files) : base(MessageFormat.Format(JGitText.Get().checkoutConflictWithFiles, BuildList(files))) {
		conflicting = files;
	}

	/// <summary>Get the relative paths of the conflicting files</summary>
	/// <value>
	/// the relative paths of the conflicting files (relative to the
	///         working directory root).
	/// </value>
	public virtual string[] ConflictingFiles => conflicting;

	private static string BuildList(string[] files) {
		StringBuilder builder = new StringBuilder();
		foreach (string f in files) {
			builder.Append("\n");
			//$NON-NLS-1$
			builder.Append(f);
		}
		return builder.ToString();
	}
}
