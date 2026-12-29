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

/*
 * Provides {@link Attributes} for the trees during content-merge of a three way
 * merge
 *
 * @since 7.8
 */
public interface MergeAttributes {
	internal sealed class MergeAttributes_1 : MergeAttributes {
		internal MergeAttributes_1() {
		}

		internal static readonly Attributes EMPTY_ATTRIBUTES = new Attributes();

		public Attributes Base() {
			return EMPTY_ATTRIBUTES;
		}

		public Attributes Ours() {
			return EMPTY_ATTRIBUTES;
		}

		public Attributes Theirs() {
			return EMPTY_ATTRIBUTES;
		}
	}

	/*
	 * Attributes used when the {@link TreeWalk} has no
	 * {@link AttributesNodeProvider}
	 */
	public static readonly MergeAttributes NO_ATTRIBUTES = new MergeAttributes_1();

	/*
	 * Retrieve the {@link Attributes} for the common base between ours and
	 * theirs
	 *
	 * @return {@link Attributes} for the common base between ours and theirs
	 */
	Attributes Base();

	/*
	 * Retrieve the {@link Attributes} for the 'ours' side of the merge
	 *
	 * @return {@link Attributes} for the 'ours' side of the merge
	 */
	Attributes Ours();

	/*
	 * Retrieve the {@link Attributes} for the 'theirs' side of the merge
	 *
	 * @return {@link Attributes} for the 'theirs' side of the merge
	 */
	Attributes Theirs();
}
