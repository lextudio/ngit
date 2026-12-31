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
/// The purpose of this class is to provide NLS (National Language Support)
/// configurable per thread.
/// </summary>
/// <remarks>
/// <para>
/// The <see cref="NLS.SetLocale"/> method is used to configure locale for the
/// calling thread. The locale setting is thread inheritable. This means that a
/// child thread will have the same locale setting as its creator thread until it
/// changes it explicitly.
///
/// </para><para>
/// Example of usage:
///
/// <code>
/// NLS.setLocale(Locale.GERMAN);
/// TransportText t = NLS.getBundleFor(TransportText.class);
/// </code></para>
/// </remarks>
public class NLS {
	/// <summary>
	/// The root locale constant. It is defined here because the Locale.ROOT is
	/// not defined in Java 5
	/// </summary>
	[Sharpen.JavaName("ROOT_LOCALE")] public static readonly Locale RootLocale = new Locale("", "", "");

	//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
	private static readonly InheritableThreadLocal<NLS> local = new InheritableThreadLocal<NLS>();

	/// <summary>Sets the locale for the calling thread.</summary>
	/// <param name="locale">the preferred locale</param>
	/// <remarks>
	/// The <see cref="NLS.GetBundleFor"/> method will honor this setting if it
	/// is supported by the provided resource bundle property files. Otherwise,
	/// it will use a fall back locale as described in the
	/// <see cref="TranslationBundle"/>
	/// </remarks>
	public static void SetLocale(Locale locale) {
		local.Set(new NLS(locale));
	}

	/// <summary>Sets the JVM default locale as the locale for the calling thread.</summary>
	/// <remarks>
	/// Semantically this is equivalent to
	/// <c>NLS.setLocale(Locale.getDefault())</c>.
	/// </remarks>
	public static void UseJVMDefaultLocale() {
		UseJVMDefaultInternal();
	}

	// TODO(ms): change signature of public useJVMDefaultLocale() in 5.0 to get
	// rid of this internal method
	private static NLS UseJVMDefaultInternal() {
		NLS b = new NLS(Locale.GetDefault());
		local.Set(b);
		return b;
	}

	/// <summary>
	/// Returns an instance of the translation bundle of the required type. All
	/// public String fields of the bundle instance will get their values
	/// injected as described in the
	/// <see cref="TranslationBundle"/>.
	/// </summary>
	/// <typeparam name="T">type of the translation bundle</typeparam>
	/// <param name="type">required bundle type</param>
	/// <returns>an instance of the required bundle type</returns>
	/// <exception cref="TranslationBundleLoadingException">
	/// see
	///                <see cref="TranslationBundleLoadingException"/>
	/// </exception>
	/// <exception cref="TranslationStringMissingException">
	/// see
	///                <see cref="TranslationStringMissingException"/>
	/// </exception>
	public static T GetBundleFor<T>(System.Type type) where T : TranslationBundle {
		NLS b = local.Get();
		if (b == null) {
			b = UseJVMDefaultInternal();
		}
		return b.Get<T>(type);
	}

	/// <summary>Release resources held by NLS</summary>
	public static void Clear() {
		local.Remove();
		GlobalBundleCache.Clear();
	}

	private readonly Locale locale;

	private readonly Map<System.Type, TranslationBundle> map = new ConcurrentHashMap<System.Type, TranslationBundle>();

	private NLS(Locale locale) {
		this.locale = locale;
	}

	private T Get<T>(System.Type type) where T : TranslationBundle {
		TranslationBundle bundle = map.Get(type);
		if (bundle == null) {
			bundle = GlobalBundleCache.LookupBundle<T>(locale, type);
			// There is a small opportunity for a race, which we may
			// lose. Accept defeat and return the winner's instance.
			TranslationBundle old = map.PutIfAbsent(type, bundle);
			if (old != null) {
				bundle = old;
			}
		}
		return (T)(object)bundle;
	}
}
