/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using PackConfig = NGit.Storage.Pack.PackConfig;

internal class ThreadSafeDeltaCache : DeltaCache {
	private readonly ReentrantLock @lock;

	internal ThreadSafeDeltaCache(PackConfig pc) : base(pc) {
		@lock = new ReentrantLock();
	}

	internal override bool CanCache(int length, ObjectToPack src, ObjectToPack res) {
		@lock.Lock();
		try {
			return base.CanCache(length, src, res);
		}
		finally {
			@lock.Unlock();
		}
	}

	internal override void Credit(int reservedSize) {
		@lock.Lock();
		try {
			base.Credit(reservedSize);
		}
		finally {
			@lock.Unlock();
		}
	}

	internal override DeltaCache.Ref Cache(byte[] data, int actLen, int reservedSize) {
		data = Resize(data, actLen);
		@lock.Lock();
		try {
			return base.Cache(data, actLen, reservedSize);
		}
		finally {
			@lock.Unlock();
		}
	}
}
