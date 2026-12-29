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

/*
 * Hook to allow callers to be notified on Git protocol v2 requests.
 *
 * @see UploadPack#setProtocolV2Hook(ProtocolV2Hook)
 * @since 5.1
 */
public interface ProtocolV2Hook {
	internal sealed class ProtocolV2Hook_1 : ProtocolV2Hook {
		internal ProtocolV2Hook_1() {
		}

	}

	/*
	 * The default hook implementation that does nothing.
	 */
	public static readonly ProtocolV2Hook DEFAULT = new ProtocolV2Hook_1();

	/*
	 * Handle capabilities request
	 *
	 * @param req
	 *            the capabilities request
	 * @throws ServiceMayNotContinueException
	 *             abort; the message will be sent to the user
	 * @since 5.1
	 */
	void OnCapabilities(CapabilitiesV2Request req) {
		// Do nothing by default.
	}

	/*
	 * Handle ls-refs request
	 *
	 * @param req
	 *            the ls-refs request
	 * @throws ServiceMayNotContinueException
	 *             abort; the message will be sent to the user
	 * @since 5.1
	 */
	void OnLsRefs(LsRefsV2Request req) {
		// Do nothing by default.
	}

	/*
	 * Handle fetch request
	 *
	 * @param req
	 *            the fetch request
	 * @throws ServiceMayNotContinueException
	 *             abort; the message will be sent to the user
	 */
	void OnFetch(FetchV2Request req) {
		// Do nothing by default
	}

	/*
	 * Handle object-info request
	 *
	 * @param req
	 *            the object-info request
	 * @throws ServiceMayNotContinueException
	 *             abort; the message will be sent to the user
	 * @since 5.13
	 */
	void OnObjectInfo(ObjectInfoRequest req) {
		// Do nothing by default
	}
}
