/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;

/// <summary>
/// Iterator over references inside a
/// <see cref="Reftable"/>.
/// </summary>
public abstract class RefCursor : AutoCloseable {
	/// <summary>Check if another reference is available.</summary>
	/// <returns><c>true</c> if there is another result.</returns>
	/// <exception cref="System.IO.IOException">references cannot be read.</exception>
	public abstract bool Next();

	/// <summary>
	/// Seeks forward to the first ref record lexicographically beyond
	/// <c>prefixName</c> that doesn't start with <c>prefixName</c>. If there are
	/// no more results, skipping some refs won't add new results. E.g if we create a
	/// RefCursor that returns only results with a specific prefix, skipping that
	/// prefix won't give results that are not part of the original prefix.
	/// </summary>
	/// <param name="prefixName">
	/// prefix that should be skipped. All previous refs before it
	///                   will be skipped.
	/// </param>
	/// <exception cref="System.IO.IOException">references cannot be read.</exception>
	public abstract void SeekPastPrefix(string prefixName);

	/// <summary>Get reference at the current position.</summary>
	/// <value>reference at the current position.</value>
	public abstract global::NGit.Ref Ref { get; }

	/// <summary>Whether the current reference was deleted.</summary>
	/// <returns><c>true</c> if the current reference was deleted.</returns>
	public virtual bool WasDeleted() {
		global::NGit.Ref r = Ref;
		return r.GetStorage() == global::NGit.Ref.Storage.New && r.ObjectId == null;
	}

	public abstract void Close();
}
