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

/// <summary>Fetch request from git protocol v2.</summary>
/// <remarks>This is used as an input to <see cref="IProtocolV2Hook"/>.</remarks>
public sealed class FetchV2Request : FetchRequest {
	private readonly List<ObjectId> peerHas;

	private readonly List<string> wantedRefs;

	private readonly bool doneReceived;

	private readonly bool waitForDone;

	private readonly List<string> serverOptions;

	private readonly bool sidebandAll;

	private readonly List<string> packfileUriProtocols;

	internal FetchV2Request(List<ObjectId> peerHas, List<string> wantedRefs, Set<ObjectId> wantIds, Set<ObjectId> clientShallowCommits, int deepenSince, List<string> deepenNots, int depth, global::NGit.Transport.FilterSpec filterSpec, bool doneReceived, bool waitForDone, Set<string> clientCapabilities, string agent, List<string> serverOptions, bool sidebandAll, List<string> packfileUriProtocols, string clientSID) : base(wantIds, depth, clientShallowCommits, filterSpec, clientCapabilities, deepenSince, deepenNots, agent, clientSID) {
		this.peerHas = Objects.RequireNonNull<List<ObjectId>>(peerHas);
		this.wantedRefs = Objects.RequireNonNull<List<string>>(wantedRefs);
		this.doneReceived = doneReceived;
		this.waitForDone = waitForDone;
		this.serverOptions = Objects.RequireNonNull<List<string>>(serverOptions);
		this.sidebandAll = sidebandAll;
		this.packfileUriProtocols = packfileUriProtocols;
	}

	/// <summary>Get object ids received in the "have" lines</summary>
	/// <value>object ids received in the "have" lines</value>
	internal List<ObjectId> PeerHas => peerHas;

	/// <summary>Get list of references received in "want-ref" lines</summary>
	/// <value>list of references received in "want-ref" lines</value>
	public List<string> WantedRefs => wantedRefs;

	/// <summary>Whether the request had a "done" line</summary>
	/// <returns>true if the request had a "done" line</returns>
	internal bool WasDoneReceived() {
		return doneReceived;
	}

	/// <summary>Whether the request had a "wait-for-done" line</summary>
	/// <returns>true if the request had a "wait-for-done" line</returns>
	internal bool WasWaitForDoneReceived() {
		return waitForDone;
	}

	/// <summary>
	/// Options received in server-option lines. The caller can choose to act on
	/// these in an application-specific way
	/// </summary>
	/// <value>Immutable list of server options received in the request</value>
	public List<string> ServerOptions => serverOptions;

	/// <summary>Whether "sideband-all" was received</summary>
	/// <value>true if "sideband-all" was received</value>
	internal bool SidebandAll => sidebandAll;

	internal List<string> PackfileUriProtocols => packfileUriProtocols;

	/// <summary>Get builder</summary>
	/// <returns>A builder of <see cref="FetchV2Request"/>.</returns>
	internal static FetchV2Request.Builder DoBuilder() {
		return new FetchV2Request.Builder();
	}

	/// <summary>A builder for <see cref="FetchV2Request"/>.</summary>
	internal sealed class Builder {
		internal readonly List<ObjectId> peerHas = new ArrayList<ObjectId>();

		internal readonly List<string> wantedRefs = new ArrayList<string>();

		internal readonly Set<ObjectId> wantIds = new HashSet<ObjectId>();

		internal readonly Set<ObjectId> clientShallowCommits = new HashSet<ObjectId>();

		internal readonly List<string> deepenNots = new ArrayList<string>();

		internal readonly Set<string> clientCapabilities = new HashSet<string>();

		internal int depth;

		internal int deepenSince;

		internal global::NGit.Transport.FilterSpec filterSpec = global::NGit.Transport.FilterSpec.NoFilter;

		internal bool doneReceived;

		internal bool waitForDone;

		internal string agent;

		internal string clientSID;

		internal readonly List<string> serverOptions = new ArrayList<string>();

		internal bool sidebandAll;

		internal readonly List<string> packfileUriProtocols = new ArrayList<string>();

		internal Builder() {
		}

		/// <summary>Add object the peer has</summary>
		/// <param name="objectId">object id received in a "have" line</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder AddPeerHas(ObjectId objectId) {
			peerHas.Add(objectId);
			return this;
		}

		/// <summary>Add Ref received in "want-ref" line and the object-id it refers to</summary>
		/// <param name="refName">reference name</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder AddWantedRef(string refName) {
			wantedRefs.Add(refName);
			return this;
		}

		/// <summary>Add client capability</summary>
		/// <param name="clientCapability">capability line sent by the client</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder AddClientCapability(string clientCapability) {
			clientCapabilities.Add(clientCapability);
			return this;
		}

		/// <summary>Add object received in "want" line</summary>
		/// <param name="wantId">object id received in a "want" line</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder AddWantId(ObjectId wantId) {
			wantIds.Add(wantId);
			return this;
		}

		/// <summary>Add Object received in a "shallow" line</summary>
		/// <param name="shallowOid">object id received in a "shallow" line</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder AddClientShallowCommit(ObjectId shallowOid) {
			clientShallowCommits.Add(shallowOid);
			return this;
		}

		/// <summary>Set depth received in "deepen" line</summary>
		/// <param name="d">Depth received in a "deepen" line</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder SetDepth(int d) {
			depth = d;
			return this;
		}

		/// <summary>Get depth set in request</summary>
		/// <value>
		/// depth set in the request (via a "deepen" line). Defaulting to
		///         0 if not set.
		/// </value>
		internal int Depth => depth;

		/// <summary>Whether there has been at least one ""deepen not" line</summary>
		/// <returns>
		/// true if there has been at least one "deepen not" line in the
		///         request so far
		/// </returns>
		internal bool HasDeepenNots() {
			return !deepenNots.IsEmpty();
		}

		/// <summary>Add reference received in a "deepen not" line</summary>
		/// <param name="deepenNot">reference received in a "deepen not" line</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder AddDeepenNot(string deepenNot) {
			deepenNots.Add(deepenNot);
			return this;
		}

		/// <summary>Set Unix timestamp received in a "deepen since" line</summary>
		/// <param name="value">Unix timestamp received in a "deepen since" line</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder SetDeepenSince(int value) {
			deepenSince = value;
			return this;
		}

		/// <summary>Get shallow since value</summary>
		/// <value>
		/// shallow since value, sent before in a "deepen since" line. 0
		///         by default.
		/// </value>
		internal int DeepenSince => deepenSince;

		/// <summary>Set filter spec</summary>
		/// <param name="filter">spec set in a "filter" line</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder SetFilterSpec(global::NGit.Transport.FilterSpec filter) {
			filterSpec = Objects.RequireNonNull<global::NGit.Transport.FilterSpec>(filter);
			return this;
		}

		/// <summary>Mark that the "done" line has been received.</summary>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder SetDoneReceived() {
			doneReceived = true;
			return this;
		}

		/// <summary>Mark that the "wait-for-done" line has been received.</summary>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder SetWaitForDone() {
			waitForDone = true;
			return this;
		}

		/// <summary>
		/// Value of an agent line received after the command and before the
		/// arguments. E.g. "agent=a.b.c/1.0" should set "a.b.c/1.0".
		/// </summary>
		/// <param name="agentValue">
		/// the client-supplied agent capability, without the leading
		///            "agent="
		/// </param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder SetAgent(string agentValue) {
			agent = agentValue;
			return this;
		}

		/// <summary>Set value of client-supplied session capability</summary>
		/// <param name="clientSIDValue">
		/// the client-supplied session capability, without the
		///            leading "session-id="
		/// </param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder SetClientSID(string clientSIDValue) {
			clientSID = clientSIDValue;
			return this;
		}

		/// <summary>
		/// Records an application-specific option supplied in a server-option
		/// line, for later retrieval with
		/// <see cref="FetchV2Request.ServerOptions"/>.
		/// </summary>
		/// <param name="value">
		/// the client-supplied server-option capability, without
		///            leading "server-option=".
		/// </param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder AddServerOption(string value) {
			serverOptions.Add(value);
			return this;
		}

		/// <summary>Set whether client sent "sideband-all</summary>
		/// <param name="value">true if client sent "sideband-all"</param>
		/// <returns>this builder</returns>
		internal FetchV2Request.Builder SetSidebandAll(bool value) {
			sidebandAll = value;
			return this;
		}

		internal FetchV2Request.Builder AddPackfileUriProtocol(string value) {
			packfileUriProtocols.Add(value);
			return this;
		}

		/// <summary>Build initialized fetch request</summary>
		/// <returns>Initialized fetch request</returns>
		internal FetchV2Request Build() {
			return new FetchV2Request(peerHas, wantedRefs, wantIds, clientShallowCommits, deepenSince, deepenNots, depth, filterSpec, doneReceived, waitForDone, clientCapabilities, agent, Collections.UnmodifiableList<string>(serverOptions), sidebandAll, Collections.UnmodifiableList<string>(packfileUriProtocols), clientSID);
		}
	}
}
