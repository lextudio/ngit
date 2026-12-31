/*
 * Copyright (C) 2011, Google Inc. and others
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
/// <see cref="PreReceiveHook"/> that delegates to a list of
/// other hooks.
/// </summary>
/// <remarks>Hooks are run in the order passed to the constructor.</remarks>
public class PreReceiveHookChain : PreReceiveHook {
	private readonly PreReceiveHook[] hooks;

	private readonly int count;

	/// <summary>Create a new hook chaining the given hooks together.</summary>
	/// <param name="hooks">hooks to execute, in order.</param>
	/// <returns>a new hook chain of the given hooks.</returns>
	public static PreReceiveHook NewChain<T0_>(List<T0_> hooks) where T0_ : class, PreReceiveHook {
		PreReceiveHook[] newHooks = new PreReceiveHook[hooks.Size()];
		int i = 0;
		foreach (PreReceiveHook hook in hooks) {
			if (hook != PreReceiveHook.Null) {
				newHooks[i++] = hook;
			}
		}
		switch (i) {
		case 0:
			return PreReceiveHook.Null;
		case 1:
			return newHooks[0];
		default:
			return new PreReceiveHookChain(newHooks, i);
		}
	}

	public virtual void OnPreReceive(ReceivePack rp, Collection<ReceiveCommand> commands) {
		for (int i = 0; i < count; i++) {
			hooks[i].OnPreReceive(rp, commands);
		}
	}

	private PreReceiveHookChain(PreReceiveHook[] hooks, int count) {
		this.hooks = hooks;
		this.count = count;
	}
}
