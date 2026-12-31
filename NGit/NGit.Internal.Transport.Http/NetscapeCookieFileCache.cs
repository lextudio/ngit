/*
 * Copyright (C) 2018, Konrad Windszus <konrad_w@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Http;

using Sharpen;
using HttpConfig = NGit.Transport.HttpConfig;

/// <summary>
/// A cache of all known cookie files (<see cref="NetscapeCookieFile"/>). May contain
/// at most <c>n</c> entries, where the least-recently used one is evicted as
/// soon as more entries are added. The maximum number of entries (=<c>n</c>)
/// can be set via the git config key <c>http.cookieFileCacheLimit</c>. By
/// default it is set to 10.
/// </summary>
/// <seealso cref="NetscapeCookieFile"/>
/// <remarks>
/// The cache is global, i.e. it is shared among all consumers within the same
/// Java process.
/// </remarks>
public class NetscapeCookieFileCache {
	private readonly global::NGit.Util.LRUMap<Path, NetscapeCookieFile> cookieFileMap;

	private static NetscapeCookieFileCache instance;

	private NetscapeCookieFileCache(HttpConfig config) {
		cookieFileMap = new global::NGit.Util.LRUMap<Path, NetscapeCookieFile>(config.CookieFileCacheLimit, config.CookieFileCacheLimit);
	}

	/// <summary>Get singleton instance</summary>
	/// <param name="config">the config which defines the limit for this cache</param>
	/// <returns>
	/// the singleton instance of the cookie file cache. If the cache has
	///         already been created the given config is ignored (even if it
	///         differs from the config, with which the cache has originally been
	///         created)
	/// </returns>
	public static NetscapeCookieFileCache GetInstance(HttpConfig config) {
		if (instance == null) {
			return new NetscapeCookieFileCache(config);
		}
		return instance;
	}

	/// <summary>Get a cache entry</summary>
	/// <param name="path">the path of the cookie file to retrieve</param>
	/// <returns>the cache entry belonging to the requested file</returns>
	public virtual NetscapeCookieFile GetEntry(Path path) {
		if (!cookieFileMap.ContainsKey(path)) {
			lock (typeof(NetscapeCookieFileCache)) {
				if (!cookieFileMap.ContainsKey(path)) {
					cookieFileMap.Put(path, new NetscapeCookieFile(path));
				}
			}
		}
		return cookieFileMap.Get(path);
	}
}
