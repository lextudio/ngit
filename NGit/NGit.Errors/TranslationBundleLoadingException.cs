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

/*
 * This exception will be thrown when a translation bundle loading
 * fails.
 */
public class TranslationBundleLoadingException : TranslationBundleException {
	/*
	 * Construct a
	 * {@link org.eclipse.jgit.errors.TranslationBundleLoadingException} for the
	 * specified bundle class and locale.
	 *
	 * @param bundleClass
	 *            the bundle class for which the loading failed
	 * @param locale
	 *            the locale for which the loading failed
	 * @param cause
	 *            the original exception thrown from the
	 *            {@link java.util.ResourceBundle#getBundle(String, Locale)}
	 *            method.
	 */
	public TranslationBundleLoadingException(System.Type bundleClass, global::Sharpen.Locale locale, System.Exception cause) : base("Loading of translation bundle failed for [" + bundleClass.GetName() + ", " + locale.ToString() + "]", bundleClass, locale, cause) {
		//$NON-NLS-1$
		//$NON-NLS-1$ //$NON-NLS-2$
	}
}
