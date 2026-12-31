/*
 * Copyright (C) 2018, Google LLC. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>Hook to allow callers to be notified on Git protocol v2 requests.</summary>
/// <seealso cref="UploadPack.ProtocolV2Hook"/>
[Sharpen.JavaName("ProtocolV2Hook")]
public interface IProtocolV2Hook {
	internal sealed class ProtocolV2Hook_1 : IProtocolV2Hook {
		internal ProtocolV2Hook_1() {
		}

	}

	/// <summary>The default hook implementation that does nothing.</summary>
	[Sharpen.JavaName("DEFAULT")] public static readonly IProtocolV2Hook Default = new ProtocolV2Hook_1();

	/// <summary>Handle capabilities request</summary>
	/// <param name="req">the capabilities request</param>
	/// <exception cref="ServiceMayNotContinueException">abort; the message will be sent to the user</exception>
	void OnCapabilities(CapabilitiesV2Request req) {
		// Do nothing by default.
	}

	/// <summary>Handle ls-refs request</summary>
	/// <param name="req">the ls-refs request</param>
	/// <exception cref="ServiceMayNotContinueException">abort; the message will be sent to the user</exception>
	void OnLsRefs(LsRefsV2Request req) {
		// Do nothing by default.
	}

	/// <summary>Handle fetch request</summary>
	/// <param name="req">the fetch request</param>
	/// <exception cref="ServiceMayNotContinueException">abort; the message will be sent to the user</exception>
	void OnFetch(FetchV2Request req) {
		// Do nothing by default
	}

	/// <summary>Handle object-info request</summary>
	/// <param name="req">the object-info request</param>
	/// <exception cref="ServiceMayNotContinueException">abort; the message will be sent to the user</exception>
	void OnObjectInfo(ObjectInfoRequest req) {
		// Do nothing by default
	}
}
