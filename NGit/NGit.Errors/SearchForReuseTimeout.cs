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

/*
 * Thrown when the search for reuse phase times out.
 *
 * @since 5.13
 */
public class SearchForReuseTimeout : System.IO.IOException {
	/*
	 * Construct a search for reuse timeout error.
	 *
	 * @param timeout
	 *            time exceeded during the search for reuse phase.
	 */
	public SearchForReuseTimeout(Duration timeout) : base(MessageFormat.Format(JGitText.Get().searchForReuseTimeout, Long.ValueOf(timeout.GetSeconds()))) {
	}
}
