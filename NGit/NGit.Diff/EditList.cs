/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;

/// <summary>Specialized list of <see cref="Edit"/>s in a document.</summary>
public class EditList : ArrayList<Edit> {
	/// <summary>Construct an edit list containing a single edit.</summary>
	/// <param name="edit">the edit to return in the list.</param>
	/// <returns>list containing only <c>edit</c>.</returns>
	public static EditList Singleton(Edit edit) {
		EditList res = new EditList(1);
		res.Add(edit);
		return res;
	}

	/// <summary>Create a new, empty edit list.</summary>
	public EditList() : base(16) {
	}

	/// <summary>Create an empty edit list with the specified capacity.</summary>
	/// <param name="capacity">
	/// the initial capacity of the edit list. If additional edits are
	///            added to the list, it will be grown to support them.
	/// </param>
	public EditList(int capacity) : base(capacity) {
	}

	public override string ToString() {
		return "EditList" + base.ToString();
		//$NON-NLS-1$
	}
}
