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

/// <summary>Capabilities protocol v2 request.</summary>
/// <remarks>This is used as an input to <see cref="IProtocolV2Hook"/>.</remarks>
public sealed class CapabilitiesV2Request {
	private CapabilitiesV2Request() {
	}

	/// <summary>Create builder</summary>
	/// <returns>A builder of <see cref="CapabilitiesV2Request"/>.</returns>
	public static CapabilitiesV2Request.Builder DoBuilder() {
		return new CapabilitiesV2Request.Builder();
	}

	/// <summary>A builder for <see cref="CapabilitiesV2Request"/>.</summary>
	public sealed class Builder {
		internal Builder() {
		}

		/// <summary>Build the request</summary>
		/// <returns>CapabilitiesV2Request</returns>
		public CapabilitiesV2Request Build() {
			return new CapabilitiesV2Request();
		}
	}
}
