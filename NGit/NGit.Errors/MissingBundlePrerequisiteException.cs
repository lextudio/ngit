/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2009, Sasa Zivkov <sasa.zivkov@sap.com> and others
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
using ObjectId = NGit.ObjectId;
using URIish = NGit.Transport.URIish;

/// <summary>Indicates a base/common object was required, but is not found.</summary>
public class MissingBundlePrerequisiteException : TransportException {
	private static string Format(Map<ObjectId, string> missingCommits) {
		StringBuilder r = new StringBuilder();
		r.Append(JGitText.Get().missingPrerequisiteCommits);
		foreach (Map.Entry<ObjectId, string> e in missingCommits.EntrySet()) {
			r.Append("\n  ");
			//$NON-NLS-1$
			r.Append(e.GetKey().Name());
			if (e.GetValue() != null) {
				r.Append(" ").Append(e.GetValue());
			}
			//$NON-NLS-1$
		}
		return r.ToString();
	}

	/// <summary>Constructs a MissingBundlePrerequisiteException for a set of objects.</summary>
	/// <param name="uri">URI used for transport</param>
	/// <param name="missingCommits">
	/// the Map of the base/common object(s) we don't have. Keys are
	///            ids of the missing objects and values are short descriptions.
	/// </param>
	public MissingBundlePrerequisiteException(URIish uri, Map<ObjectId, string> missingCommits) : base(uri, Format(missingCommits)) {
	}
}
