/*
 * Copyright (C) 2019, Google LLC. and others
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
/// <see cref="ProtocolV2Hook"/> that delegates to a list of
/// other hooks.
/// </summary>
/// <remarks>
/// Hooks are run in the order passed to the constructor. If running a method on
/// one hook throws an exception, execution of remaining hook methods is aborted.
/// </remarks>
public class ProtocolV2HookChain : ProtocolV2Hook {
	private readonly List<ProtocolV2Hook> hooks;

	/// <summary>Create a new hook chaining the given hooks together.</summary>
	/// <param name="hooks">hooks to execute, in order.</param>
	/// <returns>a new hook chain of the given hooks.</returns>
	public static ProtocolV2Hook NewChain<T0_>(List<T0_> hooks) where T0_ : class, ProtocolV2Hook {
		List<ProtocolV2Hook> newHooks = Collections.ListOf<ProtocolV2Hook>(hooks).Stream().Filter(new PredicateLambda<ProtocolV2Hook>((hook) => !hook.Equals(ProtocolV2Hook.DEFAULT))).Collect<List<ProtocolV2Hook>, object>(Collectors.ToList<ProtocolV2Hook>());
		if (newHooks.IsEmpty()) {
			return ProtocolV2Hook.DEFAULT;
		}
		else if (newHooks.Size() == 1) {
			return newHooks.Get(0);
		}
		else {
			return new ProtocolV2HookChain(newHooks);
		}
	}

	public virtual void OnCapabilities(CapabilitiesV2Request req) {
		foreach (ProtocolV2Hook hook in hooks) {
			hook.OnCapabilities(req);
		}
	}

	public virtual void OnLsRefs(LsRefsV2Request req) {
		foreach (ProtocolV2Hook hook in hooks) {
			hook.OnLsRefs(req);
		}
	}

	public virtual void OnFetch(FetchV2Request req) {
		foreach (ProtocolV2Hook hook in hooks) {
			hook.OnFetch(req);
		}
	}

	public virtual void OnObjectInfo(ObjectInfoRequest req) {
		foreach (ProtocolV2Hook hook in hooks) {
			hook.OnObjectInfo(req);
		}
	}

	private ProtocolV2HookChain(List<ProtocolV2Hook> hooks) {
		this.hooks = Collections.UnmodifiableList<ProtocolV2Hook>(hooks);
	}
}
