/*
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

/// <summary>An exception detailing multiple reasons for failure.</summary>
public class CompoundException : System.Exception {
	private static string Format(Collection<System.Exception> causes) {
		StringBuilder msg = new StringBuilder();
		msg.Append(JGitText.Get().failureDueToOneOfTheFollowing);
		foreach (System.Exception c in causes) {
			msg.Append("  ");
			//$NON-NLS-1$
			msg.Append(c.Message);
			msg.Append("\n");
			//$NON-NLS-1$
		}
		return msg.ToString();
	}

	private readonly List<System.Exception> causeList;

	/// <summary>Constructs an exception detailing many potential reasons for failure.</summary>
	/// <param name="why">Two or more exceptions that may have been the problem.</param>
	public CompoundException(Collection<System.Exception> why) : base(Format(why)) {
		causeList = Collections.UnmodifiableList<System.Exception>(new ArrayList<System.Exception>(why));
	}

	/// <summary>Get the complete list of reasons why this failure happened.</summary>
	/// <value>unmodifiable collection of all possible reasons.</value>
	public virtual List<System.Exception> AllCauses => causeList;
}
