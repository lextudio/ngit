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
/// This exception will be thrown when a translation string for a translation
/// bundle and locale is missing.
/// </summary>
public class TranslationStringMissingException : TranslationBundleException {
	private readonly string key;

	/// <summary>
	/// Construct a
	/// <see cref="TranslationStringMissingException"/> for the
	/// specified bundle class, locale and translation key
	/// </summary>
	/// <param name="bundleClass">the bundle class for which a translation string was missing</param>
	/// <param name="locale">the locale for which a translation string was missing</param>
	/// <param name="key">the key of the missing translation string</param>
	/// <param name="cause">
	/// the original exception thrown from the
	///            <c>java.util.ResourceBundle.getString(String)</c> method.
	/// </param>
	public TranslationStringMissingException(System.Type bundleClass, global::Sharpen.Locale locale, string key, System.Exception cause) : base("Translation missing for [" + bundleClass.GetName() + ", " + locale.ToString() + ", " + key + "]", bundleClass, locale, cause) {
		//$NON-NLS-1$ //$NON-NLS-2$
		//$NON-NLS-1$ //$NON-NLS-2$
		this.key = key;
	}

	/// <summary>Get the key of the missing translation string</summary>
	/// <value>the key of the missing translation string</value>
	public virtual string Key => key;
}
