/*
 * Copyright (c) 2026 Vector Informatik GmbH
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using Attributes = NGit.Attributes.Attributes;
using IAttributesNodeProvider = NGit.Attributes.IAttributesNodeProvider;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>
/// Provides <see cref="Attributes"/> for the trees during content-merge of a three way
/// merge
/// </summary>
[Sharpen.JavaName("MergeAttributes")]
public interface IMergeAttributes {
	internal sealed class MergeAttributes_1 : IMergeAttributes {
		internal MergeAttributes_1() {
		}

		[Sharpen.JavaName("EMPTY_ATTRIBUTES")] internal static readonly Attributes EmptyAttributes = new Attributes();

		public Attributes Base() {
			return EmptyAttributes;
		}

		public Attributes Ours() {
			return EmptyAttributes;
		}

		public Attributes Theirs() {
			return EmptyAttributes;
		}
	}

	/// <summary>
	/// Attributes used when the <see cref="TreeWalk"/> has no
	/// <see cref="IAttributesNodeProvider"/>
	/// </summary>
	[Sharpen.JavaName("NO_ATTRIBUTES")] public static readonly IMergeAttributes NoAttributes = new MergeAttributes_1();

	/// <summary>
	/// Retrieve the <see cref="Attributes"/> for the common base between ours and
	/// theirs
	/// </summary>
	/// <returns><see cref="Attributes"/> for the common base between ours and theirs</returns>
	Attributes Base();

	/// <summary>Retrieve the <see cref="Attributes"/> for the 'ours' side of the merge</summary>
	/// <returns><see cref="Attributes"/> for the 'ours' side of the merge</returns>
	Attributes Ours();

	/// <summary>Retrieve the <see cref="Attributes"/> for the 'theirs' side of the merge</summary>
	/// <returns><see cref="Attributes"/> for the 'theirs' side of the merge</returns>
	Attributes Theirs();
}
