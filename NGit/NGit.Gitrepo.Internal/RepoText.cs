/*
 * Copyright (C) 2014, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Gitrepo.Internal;

using Sharpen;
using NLS = NGit.Nls.NLS;
using TranslationBundle = NGit.Nls.TranslationBundle;

/*
 * Translation bundle for repo command
 */
public class RepoText : TranslationBundle {
	/*
	 * Get an instance of this translation bundle
	 *
	 * @return an instance of this translation bundle
	 */
	public static RepoText Get() {
		return NLS.GetBundleFor<RepoText>(typeof(RepoText));
	}

	// @formatter:off
	/**/
	public string errorIncludeFile;

	/**/
	public string errorIncludeNotImplemented;

	/**/
	public string errorNoDefault;

	/**/
	public string errorNoDefaultFilename;

	/**/
	public string errorNoFetch;

	/**/
	public string errorParsingManifestFile;

	/**/
	public string errorRemoteUnavailable;

	/**/
	public string invalidManifest;

	/**/
	public string invalidManifestInclude;

	/**/
	public string repoCommitMessage;
}
