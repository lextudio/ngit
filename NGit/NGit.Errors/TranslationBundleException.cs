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

/// <summary>Common base class for all translation bundle related exceptions.</summary>
public abstract class TranslationBundleException : Sharpen.RuntimeException {
	private readonly System.Type bundleClass;

	private readonly global::Sharpen.Locale locale;

	/// <summary>
	/// Construct an instance of
	/// <see cref="TranslationBundleException"/>
	/// </summary>
	/// <param name="message">exception message</param>
	/// <param name="bundleClass">bundle class for which the exception occurred</param>
	/// <param name="locale">locale for which the exception occurred</param>
	/// <param name="cause">
	/// original exception that caused this exception. Usually thrown
	///            from the <c>java.util.ResourceBundle</c> class.
	/// </param>
	protected internal TranslationBundleException(string message, System.Type bundleClass, global::Sharpen.Locale locale, System.Exception cause) : base(message, cause) {
		this.bundleClass = bundleClass;
		this.locale = locale;
	}

	/// <summary>Get bundle class</summary>
	/// <value>bundle class for which the exception occurred</value>
	public System.Type BundleClass => bundleClass;

	/// <summary>Get locale for which the exception occurred</summary>
	/// <value>locale for which the exception occurred</value>
	public global::Sharpen.Locale Locale => locale;
}
