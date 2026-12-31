/*
 * Copyright (C) 2018, 2022 Google LLC. and others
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

/// <summary>Fetch request in the V0/V1 protocol.</summary>
internal sealed class FetchV0Request : FetchRequest {
	internal FetchV0Request(Set<ObjectId> wantIds, int depth, Set<ObjectId> clientShallowCommits, global::NGit.Transport.FilterSpec filterSpec, Set<string> clientCapabilities, int deepenSince, List<string> deepenNotRefs, string agent, string clientSID) : base(wantIds, depth, clientShallowCommits, filterSpec, clientCapabilities, deepenSince, deepenNotRefs, agent, clientSID) {
	}

	internal sealed class Builder {
		internal int depth;

		internal readonly List<string> deepenNots = new ArrayList<string>();

		internal int deepenSince;

		internal readonly Set<ObjectId> wantIds = new HashSet<ObjectId>();

		internal readonly Set<ObjectId> clientShallowCommits = new HashSet<ObjectId>();

		internal global::NGit.Transport.FilterSpec filterSpec = global::NGit.Transport.FilterSpec.NO_FILTER;

		internal readonly Set<string> clientCaps = new HashSet<string>();

		internal string agent;

		internal string clientSID;

		/// <summary>Add wantId</summary>
		/// <param name="objectId">object id received in a "want" line</param>
		/// <returns>this builder</returns>
		internal FetchV0Request.Builder AddWantId(ObjectId objectId) {
			wantIds.Add(objectId);
			return this;
		}

		/// <summary>Set depth</summary>
		/// <param name="d">depth set in a "deepen" line</param>
		/// <returns>this builder</returns>
		internal FetchV0Request.Builder SetDepth(int d) {
			depth = d;
			return this;
		}

		/// <summary>Get depth</summary>
		/// <value>
		/// depth set in the request (via a "deepen" line). Defaulting to
		///         0 if not set.
		/// </value>
		internal int Depth => depth;

		/// <summary>Whether there's at least one "deepen not" line</summary>
		/// <returns>
		/// true if there has been at least one "deepen not" line in the
		///         request so far
		/// </returns>
		internal bool HasDeepenNots() {
			return !deepenNots.IsEmpty();
		}

		/// <summary>Add "deepen not"</summary>
		/// <param name="deepenNot">reference received in a "deepen not" line</param>
		/// <returns>this builder</returns>
		internal FetchV0Request.Builder AddDeepenNot(string deepenNot) {
			deepenNots.Add(deepenNot);
			return this;
		}

		/// <summary>Set "deepen since"</summary>
		/// <param name="value">Unix timestamp received in a "deepen since" line</param>
		/// <returns>this builder</returns>
		internal FetchV0Request.Builder SetDeepenSince(int value) {
			deepenSince = value;
			return this;
		}

		/// <summary>Get "deepen since</summary>
		/// <value>
		/// shallow since value, sent before in a "deepen since" line. 0
		///         by default.
		/// </value>
		internal int DeepenSince => deepenSince;

		/// <summary>Add client shallow commit</summary>
		/// <param name="shallowOid">object id received in a "shallow" line</param>
		/// <returns>this builder</returns>
		internal FetchV0Request.Builder AddClientShallowCommit(ObjectId shallowOid) {
			clientShallowCommits.Add(shallowOid);
			return this;
		}

		/// <summary>Add client capabilities</summary>
		/// <param name="clientCapabilities">
		/// client capabilities sent by the client in the first want
		///            line of the request
		/// </param>
		/// <returns>this builder</returns>
		internal FetchV0Request.Builder AddClientCapabilities(Collection<string> clientCapabilities) {
			clientCaps.AddAll(clientCapabilities);
			return this;
		}

		/// <summary>Set agent</summary>
		/// <param name="clientAgent">agent line sent by the client in the request body</param>
		/// <returns>this builder</returns>
		internal FetchV0Request.Builder SetAgent(string clientAgent) {
			agent = clientAgent;
			return this;
		}

		/// <summary>Set client session id</summary>
		/// <param name="clientSID">session-id line sent by the client in the request body</param>
		/// <returns>this builder</returns>
		internal FetchV0Request.Builder SetClientSID(string clientSID) {
			this.clientSID = clientSID;
			return this;
		}

		/// <summary>Set filter spec</summary>
		/// <param name="filter">the filter set in a filter line</param>
		/// <returns>this builder</returns>
		internal FetchV0Request.Builder SetFilterSpec(global::NGit.Transport.FilterSpec filter) {
			filterSpec = Objects.RequireNonNull<global::NGit.Transport.FilterSpec>(filter);
			return this;
		}

		internal FetchV0Request Build() {
			return new FetchV0Request(wantIds, depth, clientShallowCommits, filterSpec, clientCaps, deepenSince, deepenNots, agent, clientSID);
		}
	}
}
