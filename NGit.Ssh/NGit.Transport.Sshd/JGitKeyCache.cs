/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;

/// <summary>
/// A simple <see cref="IKeyCache"/>. JGit uses one such cache in its
/// <see cref="SshdSessionFactory"/> to avoid loading keys multiple times.
/// </summary>
public class JGitKeyCache : IKeyCache {
	private AtomicReference<Map<Path, KeyPair>> cache = new AtomicReference<Map<Path, KeyPair>>(new ConcurrentHashMap<Path, KeyPair>());

	public virtual KeyPair Get(Path path, Function<Path, KeyPair> loader) {
		return cache.Get().ComputeIfAbsent(path, loader);
	}

	public virtual void Close() {
		Map<Path, KeyPair> map = cache.GetAndSet(null);
		if (map == null) {
			return;
		}
		foreach (KeyPair k in map.Values()) {
			PrivateKey p = k.GetPrivate();
			try {
				p.Destroy();
			}
			catch (DestroyFailedException e) {
				// Ignore here. We did our best.
			}
		}
		map.Clear();
	}
}
