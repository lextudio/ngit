/*
 * Copyright (C) 2010, Sasa Zivkov <sasa.zivkov@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>
/// This exception will be thrown when a translation bundle loading
/// fails.
/// </summary>
public class TranslationBundleLoadingException : TranslationBundleException {
	/// <summary>
	/// Construct a
	/// <see cref="TranslationBundleLoadingException"/> for the
	/// specified bundle class and locale.
	/// </summary>
	/// <param name="bundleClass">the bundle class for which the loading failed</param>
	/// <param name="locale">the locale for which the loading failed</param>
	/// <param name="cause">
	/// the original exception thrown from the
	///            <c>java.util.ResourceBundle.getBundle(String, Locale)</c>
	///            method.
	/// </param>
	public TranslationBundleLoadingException(System.Type bundleClass, global::Sharpen.Locale locale, System.Exception cause) : base("Loading of translation bundle failed for [" + bundleClass.GetName() + ", " + locale.ToString() + "]", bundleClass, locale, cause) {
		//$NON-NLS-1$
		//$NON-NLS-1$ //$NON-NLS-2$
	}
}
