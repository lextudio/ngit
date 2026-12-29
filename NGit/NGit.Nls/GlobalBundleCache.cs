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

/*
 * Global cache of translation bundles.
 * <p>
 * Every translation bundle will be cached here when it gets loaded for the
 * first time from a thread. Another lookup for the same translation bundle
 * (same locale and type) from the same or a different thread will return the
 * cached one.
 * <p>
 * Note that NLS instances maintain per-thread Map of loaded translation
 * bundles. Once a thread accesses a translation bundle it will keep reference
 * to it and will not call {@link #lookupBundle(Locale, Class)} again for the
 * same translation bundle as long as its locale doesn't change.
 */
internal class GlobalBundleCache {
	private static readonly Map<Locale, Map<System.Type, TranslationBundle>> cachedBundles = new HashMap<Locale, Map<System.Type, TranslationBundle>>();

	/*
	 * Looks up for a translation bundle in the global cache. If found returns
	 * the cached bundle. If not found creates a new instance puts it into the
	 * cache and returns it.
	 *
	 * @param <T>
	 *            required bundle type
	 * @param locale
	 *            the preferred locale
	 * @param type
	 *            required bundle type
	 * @return an instance of the required bundle type
	 * @exception TranslationBundleLoadingException see {@link TranslationBundle#load(Locale)}
	 * @exception TranslationStringMissingException see {@link TranslationBundle#load(Locale)}
	 */
	internal static T LookupBundle<T>(Locale locale, System.Type type) where T : TranslationBundle {
		lock (typeof(GlobalBundleCache)) {
			try {
				Map<System.Type, TranslationBundle> bundles = cachedBundles.Get(locale);
				if (bundles == null) {
					bundles = new HashMap<System.Type, TranslationBundle>();
					cachedBundles.Put(locale, bundles);
				}
				TranslationBundle bundle = bundles.Get(type);
				if (bundle == null) {
					bundle = ((T)type.GetDeclaredConstructor().NewInstance());
					bundle.Load(locale);
					bundles.Put(type, bundle);
				}
				return (T)(object)bundle;
			}
			catch (InstantiationException e) {
				throw new Sharpen.Error(Throwables.TextOf(e), e);
			}
			catch (IllegalAccessException e) {
				throw new Sharpen.Error(Throwables.TextOf(e), e);
			}
			catch (InvocationTargetException e) {
				throw new Sharpen.Error(Throwables.TextOf(e), e);
			}
			catch (NoSuchMethodException e) {
				throw new Sharpen.Error(Throwables.TextOf(e), e);
			}
		}
	}

	internal static void Clear() {
		cachedBundles.Clear();
	}
}
