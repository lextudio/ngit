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

/*
 * Fetch request in the V0/V1 protocol.
 */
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

		/*
		 * Add wantId
		 *
		 * @param objectId
		 *            object id received in a "want" line
		 * @return this builder
		 */
		internal FetchV0Request.Builder AddWantId(ObjectId objectId) {
			wantIds.Add(objectId);
			return this;
		}

		/*
		 * Set depth
		 *
		 * @param d
		 *            depth set in a "deepen" line
		 * @return this builder
		 */
		internal FetchV0Request.Builder SetDepth(int d) {
			depth = d;
			return this;
		}

		/*
		 * Get depth
		 *
		 * @return depth set in the request (via a "deepen" line). Defaulting to
		 *         0 if not set.
		 */
		internal int Depth => depth;

		/*
		 * Whether there's at least one "deepen not" line
		 *
		 * @return true if there has been at least one "deepen not" line in the
		 *         request so far
		 */
		internal bool HasDeepenNots() {
			return !deepenNots.IsEmpty();
		}

		/*
		 * Add "deepen not"
		 *
		 * @param deepenNot
		 *            reference received in a "deepen not" line
		 * @return this builder
		 */
		internal FetchV0Request.Builder AddDeepenNot(string deepenNot) {
			deepenNots.Add(deepenNot);
			return this;
		}

		/*
		 * Set "deepen since"
		 *
		 * @param value
		 *            Unix timestamp received in a "deepen since" line
		 * @return this builder
		 */
		internal FetchV0Request.Builder SetDeepenSince(int value) {
			deepenSince = value;
			return this;
		}

		/*
		 * Get "deepen since
		 *
		 * @return shallow since value, sent before in a "deepen since" line. 0
		 *         by default.
		 */
		internal int DeepenSince => deepenSince;

		/*
		 * Add client shallow commit
		 *
		 * @param shallowOid
		 *            object id received in a "shallow" line
		 * @return this builder
		 */
		internal FetchV0Request.Builder AddClientShallowCommit(ObjectId shallowOid) {
			clientShallowCommits.Add(shallowOid);
			return this;
		}

		/*
		 * Add client capabilities
		 *
		 * @param clientCapabilities
		 *            client capabilities sent by the client in the first want
		 *            line of the request
		 * @return this builder
		 */
		internal FetchV0Request.Builder AddClientCapabilities(Collection<string> clientCapabilities) {
			clientCaps.AddAll(clientCapabilities);
			return this;
		}

		/*
		 * Set agent
		 *
		 * @param clientAgent
		 *            agent line sent by the client in the request body
		 * @return this builder
		 */
		internal FetchV0Request.Builder SetAgent(string clientAgent) {
			agent = clientAgent;
			return this;
		}

		/*
		 * Set client session id
		 *
		 * @param clientSID
		 *            session-id line sent by the client in the request body
		 * @return this builder
		 */
		internal FetchV0Request.Builder SetClientSID(string clientSID) {
			this.clientSID = clientSID;
			return this;
		}

		/*
		 * Set filter spec
		 *
		 * @param filter
		 *            the filter set in a filter line
		 * @return this builder
		 */
		internal FetchV0Request.Builder SetFilterSpec(global::NGit.Transport.FilterSpec filter) {
			filterSpec = Objects.RequireNonNull<global::NGit.Transport.FilterSpec>(filter);
			return this;
		}

		internal FetchV0Request Build() {
			return new FetchV0Request(wantIds, depth, clientShallowCommits, filterSpec, clientCaps, deepenSince, deepenNots, agent, clientSID);
		}
	}
}
