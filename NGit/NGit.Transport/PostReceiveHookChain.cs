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
/// <see cref="PostReceiveHook"/> that delegates to a list
/// of other hooks.
/// </summary>
/// <remarks>Hooks are run in the order passed to the constructor.</remarks>
public class PostReceiveHookChain : PostReceiveHook {
	private readonly PostReceiveHook[] hooks;

	private readonly int count;

	/// <summary>Create a new hook chaining the given hooks together.</summary>
	/// <param name="hooks">hooks to execute, in order.</param>
	/// <returns>a new hook chain of the given hooks.</returns>
	public static PostReceiveHook NewChain<T0_>(List<T0_> hooks) where T0_ : class, PostReceiveHook {
		PostReceiveHook[] newHooks = new PostReceiveHook[hooks.Size()];
		int i = 0;
		foreach (PostReceiveHook hook in hooks) {
			if (hook != PostReceiveHook.NULL) {
				newHooks[i++] = hook;
			}
		}
		switch (i) {
		case 0:
			return PostReceiveHook.NULL;
		case 1:
			return newHooks[0];
		default:
			return new PostReceiveHookChain(newHooks, i);
		}
	}

	public virtual void OnPostReceive(ReceivePack rp, Collection<ReceiveCommand> commands) {
		for (int i = 0; i < count; i++) {
			hooks[i].OnPostReceive(rp, commands);
		}
	}

	private PostReceiveHookChain(PostReceiveHook[] hooks, int count) {
		this.hooks = hooks;
		this.count = count;
	}
}
