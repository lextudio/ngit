/*
 * Copyright (C) 2012, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>
/// <see cref="AdvertiseRefsHook"/> that delegates to a list
/// of other hooks.
/// </summary>
/// <remarks>
/// Hooks are run in the order passed to the constructor. A hook may inspect or
/// modify the results of the previous hooks in the chain by calling
/// <see cref="UploadPack.AdvertisedRefs"/>, or
/// <see cref="ReceivePack.AdvertisedRefs"/> or
/// <see cref="ReceivePack.AdvertisedObjects"/>.
/// </remarks>
public class AdvertiseRefsHookChain : AdvertiseRefsHook {
	private readonly AdvertiseRefsHook[] hooks;

	private readonly int count;

	/// <summary>Create a new hook chaining the given hooks together.</summary>
	/// <param name="hooks">hooks to execute, in order.</param>
	/// <returns>a new hook chain of the given hooks.</returns>
	public static AdvertiseRefsHook NewChain<T0_>(List<T0_> hooks) where T0_ : class, AdvertiseRefsHook {
		AdvertiseRefsHook[] newHooks = new AdvertiseRefsHook[hooks.Size()];
		int i = 0;
		foreach (AdvertiseRefsHook hook in hooks) {
			if (hook != AdvertiseRefsHook.DEFAULT) {
				newHooks[i++] = hook;
			}
		}
		switch (i) {
		case 0:
			return AdvertiseRefsHook.DEFAULT;
		case 1:
			return newHooks[0];
		default:
			return new AdvertiseRefsHookChain(newHooks, i);
		}
	}

	public virtual void AdvertiseRefs(ReceivePack rp) {
		for (int i = 0; i < count; i++) {
			hooks[i].AdvertiseRefs(rp);
		}
	}

	public virtual void AdvertiseRefs(UploadPack rp) {
		for (int i = 0; i < count; i++) {
			hooks[i].AdvertiseRefs(rp);
		}
	}

	private AdvertiseRefsHookChain(AdvertiseRefsHook[] hooks, int count) {
		this.hooks = hooks;
		this.count = count;
	}
}
