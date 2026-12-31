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
using ObjectId = NGit.ObjectId;

/// <summary>
/// <see cref="IPreUploadHook"/> that delegates to a list of
/// other hooks.
/// </summary>
/// <remarks>
/// Hooks are run in the order passed to the constructor. If running a method on
/// one hook throws an exception, execution of remaining hook methods is aborted.
/// </remarks>
public class PreUploadHookChain : IPreUploadHook {
	private readonly List<IPreUploadHook> hooks;

	/// <summary>Create a new hook chaining the given hooks together.</summary>
	/// <param name="hooks">hooks to execute, in order.</param>
	/// <returns>a new hook chain of the given hooks.</returns>
	public static IPreUploadHook NewChain(List<IPreUploadHook> hooks) {
		List<IPreUploadHook> newHooks = hooks.Stream().Filter(new PredicateLambda<IPreUploadHook>((hook) => !hook.Equals(IPreUploadHook.Null))).Collect<List<IPreUploadHook>, object>(Collectors.ToList<IPreUploadHook>());
		if (newHooks.IsEmpty()) {
			return IPreUploadHook.Null;
		}
		else if (newHooks.Size() == 1) {
			return newHooks.Get(0);
		}
		else {
			return new PreUploadHookChain(newHooks);
		}
	}

	public virtual void OnBeginNegotiateRound<T0_>(UploadPack up, Collection<T0_> wants, int cntOffered) where T0_ : ObjectId {
		foreach (IPreUploadHook hook in hooks) {
			hook.OnBeginNegotiateRound(up, wants, cntOffered);
		}
	}

	public virtual void OnEndNegotiateRound<T0_>(UploadPack up, Collection<T0_> wants, int cntCommon, int cntNotFound, bool ready) where T0_ : ObjectId {
		foreach (IPreUploadHook hook in hooks) {
			hook.OnEndNegotiateRound(up, wants, cntCommon, cntNotFound, ready);
		}
	}

	public virtual void OnSendPack<T0_, T1_>(UploadPack up, Collection<T0_> wants, Collection<T1_> haves) where T0_ : ObjectId where T1_ : ObjectId {
		foreach (IPreUploadHook hook in hooks) {
			hook.OnSendPack(up, wants, haves);
		}
	}

	private PreUploadHookChain(List<IPreUploadHook> hooks) {
		this.hooks = Collections.UnmodifiableList<IPreUploadHook>(hooks);
	}
}
