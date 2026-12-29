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

/*
 * Provider of URIs corresponding to cached packs. For use with the
 * "packfile-uris" feature.
 * @since 5.5
 */
public interface CachedPackUriProvider {
	/*
	 * Get pack info
	 *
	 * @param pack
	 *            the cached pack for which to check if a corresponding URI
	 *            exists
	 * @param protocolsSupported
	 *            the protocols that the client has declared support for; if a
	 *            URI is returned, it must be of one of these protocols
	 * @throws IOException
	 *             implementations may throw this
	 * @return if a URI corresponds to the cached pack, an object containing the
	 *         URI and some other information; null otherwise
	 * @since 5.5
	 */
	CachedPackUriProvider.PackInfo GetInfo(CachedPack pack, Collection<string> protocolsSupported);

	/*
	 * Information about a packfile.
	 * @since 5.5
	 */
	public class PackInfo {
		internal readonly string hash;

		internal readonly string uri;

		internal readonly long size;

		/*
		 * Constructs an object containing information about a packfile.
		 *
		 * @param hash
		 *            the hash of the packfile as a hexadecimal string
		 * @param uri
		 *            the URI corresponding to the packfile
		 * @param size
		 *            the size of the packfile in bytes
		 */
		public PackInfo(string hash, string uri, long size) {
			this.hash = hash;
			this.uri = uri;
			this.size = size;
		}

		/*
		 * Get the hash of the packfile
		 *
		 * @return the hash of the packfile as a hexadecimal string
		 */
		public virtual string GetHash() {
			return hash;
		}

		/*
		 * Get the URI corresponding to the packfile
		 *
		 * @return the URI corresponding to the packfile
		 */
		public virtual string GetUri() {
			return uri;
		}

		/*
		 * Get the size of the packfile in bytes
		 *
		 * @return the size of the packfile in bytes (-1 if unknown)
		 */
		public virtual long GetSize() {
			return size;
		}
	}
}

public sealed class CachedPackUriProviderLambda(System.Func<CachedPack, Collection<string>, CachedPackUriProvider.PackInfo> body) : CachedPackUriProvider {
	public CachedPackUriProvider.PackInfo GetInfo(CachedPack a0, Collection<string> a1) {
		return body(a0, a1);
	}
}
