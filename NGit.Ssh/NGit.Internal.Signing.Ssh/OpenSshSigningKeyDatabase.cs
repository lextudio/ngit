/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Signing.Ssh;

using Sharpen;
using CachingSigningKeyDatabase = NGit.Signing.Ssh.CachingSigningKeyDatabase;
using FS = NGit.Util.FS;
using GpgConfig = NGit.GpgConfig;
using PersonIdent = NGit.PersonIdent;
using Repository = NGit.Repository;
using StringUtils = NGit.Util.StringUtils;

/*
 * A {@link CachingSigningKeyDatabase} using the OpenSSH allowed signers file
 * and the OpenSSH key revocation list.
 */
public class OpenSshSigningKeyDatabase : CachingSigningKeyDatabase {
	// Keep caches of allowed signers and KRLs. Cache by canonical path.
	private const int DEFAULT_CACHE_SIZE = 5;

	private AtomicInteger cacheSize = new AtomicInteger(DEFAULT_CACHE_SIZE);

	internal class LRU<K, V> : LinkedHashMap<K, V> {
		internal LRU(OpenSshSigningKeyDatabase outer_) : base(DEFAULT_CACHE_SIZE, 0.75f, true) {
			this.outer_ = outer_;
		}

		protected override bool RemoveEldestEntry(Map.Entry<K, V> eldest) {
			return Size() > outer_.cacheSize.Get();
		}

		internal readonly OpenSshSigningKeyDatabase outer_;
	}

	private HashMap<Path, AllowedSigners> allowedSigners;

	private HashMap<Path, OpenSshKrl> revocations;

	public virtual bool IsRevoked(Repository repository, GpgConfig config, PublicKey key) {
		string fileName = config.GetSshRevocationFile();
		if (StringUtils.IsEmptyOrNull(fileName)) {
			return false;
		}
		File file = GetFile(repository, fileName);
		OpenSshKrl revocationList;
		lock (revocations) {
			revocationList = revocations.ComputeIfAbsent(file.ToPath(), new FunctionLambda<Path, OpenSshKrl>((a0_) => new OpenSshKrl(a0_)));
		}
		return revocationList.IsRevoked(key);
	}

	public virtual string IsAllowed(Repository repository, GpgConfig config, PublicKey key, string @namespace, PersonIdent ident) {
		string fileName = config.GetSshAllowedSignersFile();
		if (StringUtils.IsEmptyOrNull(fileName)) {
			// No file configured. Git would error out.
			return null;
		}
		File file = GetFile(repository, fileName);
		AllowedSigners allowed;
		lock (allowedSigners) {
			allowed = allowedSigners.ComputeIfAbsent(file.ToPath(), new FunctionLambda<Path, AllowedSigners>((a0_) => new AllowedSigners(a0_)));
		}
		Instant gitTime = null;
		if (ident != null) {
			gitTime = ident.GetWhenAsInstant();
		}
		return allowed.IsAllowed(key, @namespace, null, gitTime);
	}

	private File GetFile(Repository repository, string fileName) {
		File file;
		if (fileName.StartsWithOrdinal("~/") || fileName.StartsWithOrdinal('~' + File.separator)) {
			file = FS.DETECTED.Resolve(FS.DETECTED.UserHome(), fileName.Substring(2));
		}
		else {
			file = new File(fileName);
			if (!file.IsAbsolute()) {
				file = new File(repository.GetWorkTree(), fileName);
			}
		}
		return file.GetCanonicalFile();
	}

	public virtual int GetCacheSize() {
		return cacheSize.Get();
	}

	public virtual void SetCacheSize(int size) {
		if (size > 0) {
			cacheSize.Set(size);
			PruneCache(size);
		}
	}

	private void PruneCache(int size) {
		Prune(allowedSigners, size);
		Prune(revocations, size);
	}

	private void Prune<T0_, T1_>(HashMap<T0_, T1_> map, int size) {
		lock (map) {
			if (map.Size() <= size) {
				return;
			}
			Iterator<object> iter = map.EntrySet().Iterator();
			int i = 0;
			while (iter.HasNext() && i < size) {
				iter.Next();
				i++;
			}
			while (iter.HasNext()) {
				iter.Next();
				iter.Remove();
			}
		}
	}

	public virtual void ClearCache() {
		lock (allowedSigners) {
			allowedSigners.Clear();
		}
		lock (revocations) {
			revocations.Clear();
		}
	}

	public OpenSshSigningKeyDatabase() {
		Init_();
	}

	private void Init_() {
		allowedSigners = new OpenSshSigningKeyDatabase.LRU<Path, AllowedSigners>(this);
		revocations = new OpenSshSigningKeyDatabase.LRU<Path, OpenSshKrl>(this);
	}
}
