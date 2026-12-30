/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using NLS = NGit.Nls.NLS;
using TranslationBundle = NGit.Nls.TranslationBundle;

/*
 * Translation bundle for the DFS storage implementation.
 */
public class DfsText : TranslationBundle {
	/*
	 * Get an instance of this translation bundle.
	 *
	 * @return instance of this translation bundle.
	 */
	public static DfsText Get() {
		return NLS.GetBundleFor<DfsText>(typeof(DfsText));
	}

	// @formatter:off
	/**/
	public string cannotReadIndex;

	/**/
	public string cannotReadCommitGraph;

	/**/
	public string shortReadOfBlock;

	/**/
	public string shortReadOfIndex;

	/**/
	public string willNotStoreEmptyPack;
}
