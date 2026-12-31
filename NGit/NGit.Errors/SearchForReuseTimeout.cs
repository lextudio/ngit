/*
 * Copyright (C) 2021, Fabio Ponciroli <ponch@gerritforge.com>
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

/// <summary>Thrown when the search for reuse phase times out.</summary>
public class SearchForReuseTimeout : System.IO.IOException {
	/// <summary>Construct a search for reuse timeout error.</summary>
	/// <param name="timeout">time exceeded during the search for reuse phase.</param>
	public SearchForReuseTimeout(Duration timeout) : base(MessageFormat.Format(JGitText.Get().searchForReuseTimeout, Long.ValueOf(timeout.GetSeconds()))) {
	}
}
