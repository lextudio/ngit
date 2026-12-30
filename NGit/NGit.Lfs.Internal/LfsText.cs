/*
 * Copyright (C) 2015, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Internal;

using Sharpen;
using NLS = NGit.Nls.NLS;
using TranslationBundle = NGit.Nls.TranslationBundle;

/*
 * Translation bundle for JGit LFS server
 */
public class LfsText : TranslationBundle {
	/*
	 * Get an instance of this translation bundle.
	 *
	 * @return an instance of this translation bundle
	 */
	public static LfsText Get() {
		return NLS.GetBundleFor<LfsText>(typeof(LfsText));
	}

	// @formatter:off
	/**/
	public string corruptLongObject;

	/**/
	public string dotLfsConfigReadFailed;

	/**/
	public string inconsistentContentLength;

	/**/
	public string inconsistentMediafileLength;

	/**/
	public string incorrectLONG_OBJECT_ID_LENGTH;

	/**/
	public string invalidLongId;

	/**/
	public string invalidLongIdLength;

	/**/
	public string lfsFailedToGetRepository;

	/**/
	public string lfsNoDownloadUrl;

	/**/
	public string lfsUnauthorized;

	/**/
	public string lfsUnavailable;

	/**/
	public string missingLocalObject;

	/**/
	public string protocolError;

	/**/
	public string repositoryNotFound;

	/**/
	public string repositoryReadOnly;

	/**/
	public string requiredHashFunctionNotAvailable;

	/**/
	public string serverFailure;

	/**/
	public string wrongAmountOfDataReceived;
}
