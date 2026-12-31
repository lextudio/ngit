/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>Creates zlib based inflaters as necessary for object decompression.</summary>
public class InflaterCache {
	[Sharpen.JavaName("SZ")] private const int Sz = 4;

	private static readonly Inflater[] inflaterCache;

	private static int openInflaterCount;

	/// <summary>Obtain an Inflater for decompression.</summary>
	/// <returns>an available inflater. Never null.</returns>
	/// <remarks>
	/// Inflaters obtained through this cache should be returned (if possible) by
	/// <see cref="InflaterCache.Release"/> to avoid garbage collection and reallocation.
	/// </remarks>
	public static Inflater Get() {
		Inflater r = GetImpl();
		return r != null ? r : new Inflater(false);
	}

	private static Inflater GetImpl() {
		lock (typeof(InflaterCache)) {
			if (openInflaterCount > 0) {
				Inflater r = inflaterCache[--openInflaterCount];
				inflaterCache[openInflaterCount] = null;
				return r;
			}
			return null;
		}
	}

	/// <summary>Release an inflater previously obtained from this cache.</summary>
	/// <param name="i">
	/// the inflater to return. May be null, in which case this method
	///            does nothing.
	/// </param>
	public static void Release(Inflater i) {
		if (i != null) {
			i.Reset();
			if (ReleaseImpl(i)) {
				i.End();
			}
		}
	}

	private static bool ReleaseImpl(Inflater i) {
		lock (typeof(InflaterCache)) {
			if (openInflaterCount < Sz) {
				inflaterCache[openInflaterCount++] = i;
				return false;
			}
			return true;
		}
	}

	private InflaterCache() {
		throw new System.NotSupportedException();
	}

	static InflaterCache() {
		{
			inflaterCache = new Inflater[Sz];
		}
	}
}
