/*
 * Copyright (C) 2010, Sasa Zivkov <sasa.zivkov@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Nls;

using Sharpen;
using TranslationBundleLoadingException = NGit.Errors.TranslationBundleLoadingException;
using TranslationStringMissingException = NGit.Errors.TranslationStringMissingException;

/// <summary>
/// Base class for all translation bundles that provides injection of translated
/// texts into public String fields.
/// </summary>
/// <remarks>
/// <para>
/// The usage pattern is shown with the following example. First define a new
/// translation bundle:
///
/// <code>
/// public class TransportText extends TranslationBundle {
/// 	public static TransportText get() {
/// 		return NLS.getBundleFor(TransportText.class);
/// 	}
///
/// 	public String repositoryNotFound;
///
/// 	public String transportError;
/// }
/// </code>
///
/// Second, define one or more resource bundle property files.
///
/// <code>
/// TransportText_en_US.properties:
/// 		repositoryNotFound=repository {0} not found
/// 		transportError=unknown error talking to {0}
/// TransportText_de.properties:
/// 		repositoryNotFound=repository {0} nicht gefunden
/// 		transportError=unbekannter Fehler während der Kommunikation mit {0}
/// ...
/// </code>
///
/// Then make use of it:
///
/// <code>
/// NLS.setLocale(Locale.GERMAN); // or skip this call to stick to the JVM default locale
/// ...
/// throw new TransportException(uri, TransportText.get().transportError);
/// </code>
///
/// The translated text is automatically injected into the public String fields
/// according to the locale set with
/// <see cref="NLS.SetLocale"/>. However, the
/// <see cref="NLS.SetLocale"/> method defines only
/// prefered locale which will be honored only if it is supported by the provided
/// resource bundle property files. Basically, this class will use
/// <c>java.util.ResourceBundle.getBundle(String, Locale)</c> method to load a
/// resource bundle. See the documentation of this method for a detailed
/// explanation of resource bundle loading strategy. After a bundle is created
/// the <see cref="TranslationBundle.EffectiveLocale"/> method can be used to determine whether the
/// bundle really corresponds to the requested locale or is a fallback.
///
/// </para><para>
/// To load a String from a resource bundle property file this class uses the
/// <c>java.util.ResourceBundle.getString(String)</c>. This method can throw the
/// <c>java.util.MissingResourceException</c> and this class is not making any
/// effort to catch and/or translate this exception.
///
/// </para><para>
/// To define a concrete translation bundle one has to:
/// </para><list type="bullet">
/// <item><description>extend this class
/// </description></item><item><description>define a public static get() method like in the example above
/// </description></item><item><description>define public static String fields for each text message
/// </description></item><item><description>make sure the translation bundle class provide public no arg constructor
/// </description></item><item><description>provide one or more resource bundle property files in the same package
/// where the translation bundle class resides
/// </description></item></list>
/// </remarks>
public abstract class TranslationBundle {
	private Locale effectiveLocale;

	private global::Sharpen.ResourceBundle resourceBundle;

	/// <summary>
	/// Get the locale used for loading the resource bundle from which the field
	/// values were taken.
	/// </summary>
	/// <returns>
	/// the locale used for loading the resource bundle from which the
	///         field values were taken.
	/// </returns>
	public virtual Locale EffectiveLocale() {
		return effectiveLocale;
	}

	/// <summary>Get the resource bundle on which this translation bundle is based.</summary>
	/// <returns>the resource bundle on which this translation bundle is based.</returns>
	public virtual global::Sharpen.ResourceBundle ResourceBundle() {
		return resourceBundle;
	}

	/// <summary>
	/// Injects locale specific text in all instance fields of this instance.
	/// Only public instance fields of type <c>String</c> are considered.
	/// </summary>
	/// <param name="locale">defines the locale to be used when loading the resource bundle</param>
	/// <exception cref="TranslationBundleLoadingException">see <see cref="TranslationBundleLoadingException"/></exception>
	/// <exception cref="TranslationStringMissingException">see <see cref="TranslationStringMissingException"/></exception>
	/// <remarks>
	/// <para>
	/// The name of this (sub)class plus the given <c>locale</c> parameter
	/// define the resource bundle to be loaded. In other words the
	/// <c>this.getClass().getName()</c> is used as the
	/// <c>baseName</c> parameter in the
	/// <c>ResourceBundle.getBundle(String, Locale)</c> parameter to load the
	/// resource bundle.
	/// </para><para></para>
	/// </remarks>
	internal virtual void Load(Locale locale) {
		System.Type bundleClass = this.GetType();
		try {
			resourceBundle = global::Sharpen.ResourceBundle.GetBundle(bundleClass.GetName(), locale, bundleClass.GetClassLoader());
		}
		catch (MissingResourceException e) {
			throw new TranslationBundleLoadingException(bundleClass, locale, e);
		}
		this.effectiveLocale = resourceBundle.GetLocale();
		foreach (Field field in Classes.GetFields(bundleClass)) {
			if (field.GetType().Equals(typeof(string))) {
				try {
					string translatedText = resourceBundle.GetString(field.GetName());
					field.Set(this, translatedText);
				}
				catch (MissingResourceException e) {
					throw new TranslationStringMissingException(bundleClass, locale, field.GetName(), e);
				}
				catch (System.ArgumentException e) {
					throw new Sharpen.Error(Throwables.TextOf(e), e);
				}
				catch (IllegalAccessException e) {
					throw new Sharpen.Error(Throwables.TextOf(e), e);
				}
			}
		}
	}
}
