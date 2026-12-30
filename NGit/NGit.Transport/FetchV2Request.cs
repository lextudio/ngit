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
 * Fetch request from git protocol v2.
 *
 * <p>
 * This is used as an input to {@link ProtocolV2Hook}.
 *
 * @since 5.1
 */
public sealed class FetchV2Request : FetchRequest {
	private readonly List<ObjectId> peerHas;

	private readonly List<string> wantedRefs;

	private readonly bool doneReceived;

	private readonly bool waitForDone;

	private readonly List<string> serverOptions;

	private readonly bool sidebandAll;

	private readonly List<string> packfileUriProtocols;

	internal FetchV2Request(List<ObjectId> peerHas, List<string> wantedRefs, Set<ObjectId> wantIds, Set<ObjectId> clientShallowCommits, int deepenSince, List<string> deepenNots, int depth, FilterSpec filterSpec, bool doneReceived, bool waitForDone, Set<string> clientCapabilities, string agent, List<string> serverOptions, bool sidebandAll, List<string> packfileUriProtocols, string clientSID) : base(wantIds, depth, clientShallowCommits, filterSpec, clientCapabilities, deepenSince, deepenNots, agent, clientSID) {
		this.peerHas = Objects.RequireNonNull<List<ObjectId>>(peerHas);
		this.wantedRefs = Objects.RequireNonNull<List<string>>(wantedRefs);
		this.doneReceived = doneReceived;
		this.waitForDone = waitForDone;
		this.serverOptions = Objects.RequireNonNull<List<string>>(serverOptions);
		this.sidebandAll = sidebandAll;
		this.packfileUriProtocols = packfileUriProtocols;
	}

	/*
	 * Get object ids received in the "have" lines
	 *
	 * @return object ids received in the "have" lines
	 */
	internal List<ObjectId> GetPeerHas() {
		return peerHas;
	}

	/*
	 * Get list of references received in "want-ref" lines
	 *
	 * @return list of references received in "want-ref" lines
	 *
	 * @since 5.4
	 */
	public List<string> GetWantedRefs() {
		return wantedRefs;
	}

	/*
	 * Whether the request had a "done" line
	 *
	 * @return true if the request had a "done" line
	 */
	internal bool WasDoneReceived() {
		return doneReceived;
	}

	/*
	 * Whether the request had a "wait-for-done" line
	 *
	 * @return true if the request had a "wait-for-done" line
	 */
	internal bool WasWaitForDoneReceived() {
		return waitForDone;
	}

	/*
	 * Options received in server-option lines. The caller can choose to act on
	 * these in an application-specific way
	 *
	 * @return Immutable list of server options received in the request
	 *
	 * @since 5.2
	 */
	public List<string> GetServerOptions() {
		return serverOptions;
	}

	/*
	 * Whether "sideband-all" was received
	 *
	 * @return true if "sideband-all" was received
	 */
	internal bool GetSidebandAll() {
		return sidebandAll;
	}

	internal List<string> GetPackfileUriProtocols() {
		return packfileUriProtocols;
	}

	/*
	 * Get builder
	 *
	 * @return A builder of {@link FetchV2Request}.
	 */
	internal static FetchV2Request.Builder DoBuilder() {
		return new FetchV2Request.Builder();
	}

	/* A builder for {@link FetchV2Request}. */
	internal sealed class Builder {
		internal readonly List<ObjectId> peerHas = new ArrayList<ObjectId>();

		internal readonly List<string> wantedRefs = new ArrayList<string>();

		internal readonly Set<ObjectId> wantIds = new HashSet<ObjectId>();

		internal readonly Set<ObjectId> clientShallowCommits = new HashSet<ObjectId>();

		internal readonly List<string> deepenNots = new ArrayList<string>();

		internal readonly Set<string> clientCapabilities = new HashSet<string>();

		internal int depth;

		internal int deepenSince;

		internal FilterSpec filterSpec = FilterSpec.NO_FILTER;

		internal bool doneReceived;

		internal bool waitForDone;

		internal string agent;

		internal string clientSID;

		internal readonly List<string> serverOptions = new ArrayList<string>();

		internal bool sidebandAll;

		internal readonly List<string> packfileUriProtocols = new ArrayList<string>();

		internal Builder() {
		}

		/*
		 * Add object the peer has
		 *
		 * @param objectId
		 *            object id received in a "have" line
		 * @return this builder
		 */
		internal FetchV2Request.Builder AddPeerHas(ObjectId objectId) {
			peerHas.Add(objectId);
			return this;
		}

		/*
		 * Add Ref received in "want-ref" line and the object-id it refers to
		 *
		 * @param refName
		 *            reference name
		 * @return this builder
		 */
		internal FetchV2Request.Builder AddWantedRef(string refName) {
			wantedRefs.Add(refName);
			return this;
		}

		/*
		 * Add client capability
		 *
		 * @param clientCapability
		 *            capability line sent by the client
		 * @return this builder
		 */
		internal FetchV2Request.Builder AddClientCapability(string clientCapability) {
			clientCapabilities.Add(clientCapability);
			return this;
		}

		/*
		 * Add object received in "want" line
		 *
		 * @param wantId
		 *            object id received in a "want" line
		 * @return this builder
		 */
		internal FetchV2Request.Builder AddWantId(ObjectId wantId) {
			wantIds.Add(wantId);
			return this;
		}

		/*
		 * Add Object received in a "shallow" line
		 *
		 * @param shallowOid
		 *            object id received in a "shallow" line
		 * @return this builder
		 */
		internal FetchV2Request.Builder AddClientShallowCommit(ObjectId shallowOid) {
			clientShallowCommits.Add(shallowOid);
			return this;
		}

		/*
		 * Set depth received in "deepen" line
		 *
		 * @param d
		 *            Depth received in a "deepen" line
		 * @return this builder
		 */
		internal FetchV2Request.Builder SetDepth(int d) {
			depth = d;
			return this;
		}

		/*
		 * Get depth set in request
		 *
		 * @return depth set in the request (via a "deepen" line). Defaulting to
		 *         0 if not set.
		 */
		internal int GetDepth() {
			return depth;
		}

		/*
		 * Whether there has been at least one ""deepen not" line
		 *
		 * @return true if there has been at least one "deepen not" line in the
		 *         request so far
		 */
		internal bool HasDeepenNots() {
			return !deepenNots.IsEmpty();
		}

		/*
		 * Add reference received in a "deepen not" line
		 *
		 * @param deepenNot
		 *            reference received in a "deepen not" line
		 * @return this builder
		 */
		internal FetchV2Request.Builder AddDeepenNot(string deepenNot) {
			deepenNots.Add(deepenNot);
			return this;
		}

		/*
		 * Set Unix timestamp received in a "deepen since" line
		 *
		 * @param value
		 *            Unix timestamp received in a "deepen since" line
		 * @return this builder
		 */
		internal FetchV2Request.Builder SetDeepenSince(int value) {
			deepenSince = value;
			return this;
		}

		/*
		 * Get shallow since value
		 *
		 * @return shallow since value, sent before in a "deepen since" line. 0
		 *         by default.
		 */
		internal int GetDeepenSince() {
			return deepenSince;
		}

		/*
		 * Set filter spec
		 *
		 * @param filter
		 *            spec set in a "filter" line
		 * @return this builder
		 */
		internal FetchV2Request.Builder SetFilterSpec(FilterSpec filter) {
			filterSpec = Objects.RequireNonNull<FilterSpec>(filter);
			return this;
		}

		/*
		 * Mark that the "done" line has been received.
		 *
		 * @return this builder
		 */
		internal FetchV2Request.Builder SetDoneReceived() {
			doneReceived = true;
			return this;
		}

		/*
		 * Mark that the "wait-for-done" line has been received.
		 *
		 * @return this builder
		 */
		internal FetchV2Request.Builder SetWaitForDone() {
			waitForDone = true;
			return this;
		}

		/*
		 * Value of an agent line received after the command and before the
		 * arguments. E.g. "agent=a.b.c/1.0" should set "a.b.c/1.0".
		 *
		 * @param agentValue
		 *            the client-supplied agent capability, without the leading
		 *            "agent="
		 * @return this builder
		 */
		internal FetchV2Request.Builder SetAgent(string agentValue) {
			agent = agentValue;
			return this;
		}

		/*
		 * Set value of client-supplied session capability
		 *
		 * @param clientSIDValue
		 *            the client-supplied session capability, without the
		 *            leading "session-id="
		 * @return this builder
		 */
		internal FetchV2Request.Builder SetClientSID(string clientSIDValue) {
			clientSID = clientSIDValue;
			return this;
		}

		/*
		 * Records an application-specific option supplied in a server-option
		 * line, for later retrieval with
		 * {@link FetchV2Request#getServerOptions}.
		 *
		 * @param value
		 *            the client-supplied server-option capability, without
		 *            leading "server-option=".
		 * @return this builder
		 */
		internal FetchV2Request.Builder AddServerOption(string value) {
			serverOptions.Add(value);
			return this;
		}

		/*
		 * Set whether client sent "sideband-all
		 *
		 * @param value
		 *            true if client sent "sideband-all"
		 * @return this builder
		 */
		internal FetchV2Request.Builder SetSidebandAll(bool value) {
			sidebandAll = value;
			return this;
		}

		internal FetchV2Request.Builder AddPackfileUriProtocol(string value) {
			packfileUriProtocols.Add(value);
			return this;
		}

		/*
		 * Build initialized fetch request
		 *
		 * @return Initialized fetch request
		 */
		internal FetchV2Request Build() {
			return new FetchV2Request(peerHas, wantedRefs, wantIds, clientShallowCommits, deepenSince, deepenNots, depth, filterSpec, doneReceived, waitForDone, clientCapabilities, agent, Collections.UnmodifiableList<string>(serverOptions), sidebandAll, Collections.UnmodifiableList<string>(packfileUriProtocols), clientSID);
		}
	}
}
