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

/*
 * {@link org.eclipse.jgit.transport.AdvertiseRefsHook} that delegates to a list
 * of other hooks.
 * <p>
 * Hooks are run in the order passed to the constructor. A hook may inspect or
 * modify the results of the previous hooks in the chain by calling
 * {@link org.eclipse.jgit.transport.UploadPack#getAdvertisedRefs()}, or
 * {@link org.eclipse.jgit.transport.ReceivePack#getAdvertisedRefs()} or
 * {@link org.eclipse.jgit.transport.ReceivePack#getAdvertisedObjects()}.
 */
public class AdvertiseRefsHookChain : AdvertiseRefsHook {
	private readonly AdvertiseRefsHook[] hooks;

	private readonly int count;

	/*
	 * Create a new hook chaining the given hooks together.
	 *
	 * @param hooks
	 *            hooks to execute, in order.
	 * @return a new hook chain of the given hooks.
	 */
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
