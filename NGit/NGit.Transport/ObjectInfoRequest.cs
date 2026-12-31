/*
 * Copyright (C) 2021, Google LLC. and others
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

/// <summary>object-info request.</summary>
/// <seealso href="https://www.kernel.org/pub/software/scm/git/docs/technical/protocol-v2.html#_object_info"/>
/// <remarks>
/// This is the parsed request for an object-info call, used as input to
/// <see cref="IProtocolV2Hook"/>.
/// </remarks>
public sealed class ObjectInfoRequest {
	private readonly List<ObjectId> objectIDs;

	private ObjectInfoRequest(List<ObjectId> objectIDs) {
		this.objectIDs = objectIDs;
	}

	/// <summary>Get object ids requested by the client</summary>
	/// <value>object IDs that the client requested.</value>
	public List<ObjectId> ObjectIDs => this.objectIDs;

	/// <summary>Create builder</summary>
	/// <returns>A builder of <see cref="ObjectInfoRequest"/>.</returns>
	public static ObjectInfoRequest.Builder DoBuilder() {
		return new ObjectInfoRequest.Builder();
	}

	/// <summary>A builder for <see cref="ObjectInfoRequest"/>.</summary>
	public sealed class Builder {
		internal List<ObjectId> objectIDs = Collections.EmptyList<ObjectId>();

		internal Builder() {
		}

		/// <summary>Set object ids</summary>
		/// <param name="value">of objectIds</param>
		/// <returns>the Builder</returns>
		public ObjectInfoRequest.Builder SetObjectIDs(List<ObjectId> value) {
			objectIDs = value;
			return this;
		}

		/// <summary>Build the request</summary>
		/// <returns>ObjectInfoRequest the request</returns>
		public ObjectInfoRequest Build() {
			return new ObjectInfoRequest(Collections.UnmodifiableList<ObjectId>(objectIDs));
		}
	}
}
