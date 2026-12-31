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
 * Common base class for all translation bundle related exceptions.
 */
public abstract class TranslationBundleException : Sharpen.RuntimeException {
	private readonly System.Type bundleClass;

	private readonly global::Sharpen.Locale locale;

	/*
	 * Construct an instance of
	 * {@link org.eclipse.jgit.errors.TranslationBundleException}
	 *
	 * @param message
	 *            exception message
	 * @param bundleClass
	 *            bundle class for which the exception occurred
	 * @param locale
	 *            locale for which the exception occurred
	 * @param cause
	 *            original exception that caused this exception. Usually thrown
	 *            from the {@link java.util.ResourceBundle} class.
	 */
	protected internal TranslationBundleException(string message, System.Type bundleClass, global::Sharpen.Locale locale, System.Exception cause) : base(message, cause) {
		this.bundleClass = bundleClass;
		this.locale = locale;
	}

	/*
	 * Get bundle class
	 *
	 * @return bundle class for which the exception occurred
	 */
	public System.Type BundleClass => bundleClass;

	/*
	 * Get locale for which the exception occurred
	 *
	 * @return locale for which the exception occurred
	 */
	public global::Sharpen.Locale Locale => locale;
}
