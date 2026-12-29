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

/*
 * Exception thrown if a conflict occurs during a merge checkout.
 */
public class CheckoutConflictException : System.IO.IOException {
	private readonly string[] conflicting;

	/*
	 * Construct a CheckoutConflictException for the specified file
	 *
	 * @param file
	 *            relative path of a file
	 */
	public CheckoutConflictException(string file) : base(MessageFormat.Format(JGitText.Get().checkoutConflictWithFile, file)) {
		conflicting = new string[] { file };
	}

	/*
	 * Construct a CheckoutConflictException for the specified set of files
	 *
	 * @param files
	 *            an array of relative file paths
	 */
	public CheckoutConflictException(string[] files) : base(MessageFormat.Format(JGitText.Get().checkoutConflictWithFiles, BuildList(files))) {
		conflicting = files;
	}

	/*
	 * Get the relative paths of the conflicting files
	 *
	 * @return the relative paths of the conflicting files (relative to the
	 *         working directory root).
	 * @since 4.4
	 */
	public virtual string[] GetConflictingFiles() {
		return conflicting;
	}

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
