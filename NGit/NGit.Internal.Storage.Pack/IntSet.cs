/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;

internal class IntSet {
	private int[] set;

	private int cnt;

	internal IntSet() {
		set = new int[64];
	}

	internal virtual bool Add(int key) {
		int high = cnt;
		int low = 0;
		if (high == 0) {
			set[0] = key;
			cnt = 1;
			return true;
		}
		do {
			int p = (low + high) >>> 1;
			if (key < set[p]) {
				high = p;
			}
			else if (key == set[p]) {
				return false;
			}
			else {
				low = p + 1;
			}
		} while (low < high);
		if (cnt == set.Length) {
			int[] n = new int[set.Length * 2];
			JavaSystem.Arraycopy(set, 0, n, 0, cnt);
			set = n;
		}
		if (low < cnt) {
			JavaSystem.Arraycopy(set, low, set, low + 1, cnt - low);
		}
		set[low] = key;
		cnt++;
		return true;
	}
}
