/*
 * Copyright (C) 2019, Google LLC. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;

/// <summary>
/// Provider of URIs corresponding to cached packs. For use with the
/// "packfile-uris" feature.
/// </summary>
[Sharpen.JavaName("CachedPackUriProvider")]
public interface ICachedPackUriProvider {
	/// <summary>Get pack info</summary>
	/// <param name="pack">
	/// the cached pack for which to check if a corresponding URI
	///            exists
	/// </param>
	/// <param name="protocolsSupported">
	/// the protocols that the client has declared support for; if a
	///            URI is returned, it must be of one of these protocols
	/// </param>
	/// <exception cref="System.IO.IOException">implementations may throw this</exception>
	/// <returns>
	/// if a URI corresponds to the cached pack, an object containing the
	///         URI and some other information; null otherwise
	/// </returns>
	ICachedPackUriProvider.PackInfo GetInfo(CachedPack pack, Collection<string> protocolsSupported);

	/// <summary>Information about a packfile.</summary>
	public class PackInfo {
		internal readonly string hash;

		internal readonly string uri;

		internal readonly long size;

		/// <summary>Constructs an object containing information about a packfile.</summary>
		/// <param name="hash">the hash of the packfile as a hexadecimal string</param>
		/// <param name="uri">the URI corresponding to the packfile</param>
		/// <param name="size">the size of the packfile in bytes</param>
		public PackInfo(string hash, string uri, long size) {
			this.hash = hash;
			this.uri = uri;
			this.size = size;
		}

		/// <summary>Get the hash of the packfile</summary>
		/// <value>the hash of the packfile as a hexadecimal string</value>
		public virtual string Hash => hash;

		/// <summary>Get the URI corresponding to the packfile</summary>
		/// <value>the URI corresponding to the packfile</value>
		public virtual string Uri => uri;

		/// <summary>Get the size of the packfile in bytes</summary>
		/// <value>the size of the packfile in bytes (-1 if unknown)</value>
		public virtual long Size => size;
	}
}

public sealed class CachedPackUriProviderLambda(System.Func<CachedPack, Collection<string>, ICachedPackUriProvider.PackInfo> body) : ICachedPackUriProvider {
	public ICachedPackUriProvider.PackInfo GetInfo(CachedPack a0, Collection<string> a1) {
		return body(a0, a1);
	}
}
