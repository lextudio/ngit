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

/// <summary>Common fields between v0/v1/v2 fetch requests.</summary>
public abstract class FetchRequest {
	internal readonly Set<ObjectId> wantIds;

	internal readonly int depth;

	internal readonly Set<ObjectId> clientShallowCommits;

	internal readonly global::NGit.Transport.FilterSpec filterSpec;

	internal readonly Set<string> clientCapabilities;

	internal readonly int deepenSince;

	internal readonly List<string> deepenNots;

	internal readonly string agent;

	internal readonly string clientSID;

	/// <summary>Initialize the common fields of a fetch request.</summary>
	/// <param name="wantIds">list of want ids</param>
	/// <param name="depth">how deep to go in the tree</param>
	/// <param name="clientShallowCommits">commits the client has without history</param>
	/// <param name="filterSpec">the filter spec</param>
	/// <param name="clientCapabilities">capabilities sent in the request</param>
	/// <param name="deepenNots">
	/// Requests that the shallow clone/fetch should be cut at these
	///            specific revisions instead of a depth.
	/// </param>
	/// <param name="deepenSince">
	/// Requests that the shallow clone/fetch should be cut at a
	///            specific time, instead of depth
	/// </param>
	/// <param name="agent">agent as reported by the client in the request body</param>
	/// <param name="clientSID">agent as reported by the client in the request body</param>
	internal FetchRequest(Set<ObjectId> wantIds, int depth, Set<ObjectId> clientShallowCommits, global::NGit.Transport.FilterSpec filterSpec, Set<string> clientCapabilities, int deepenSince, List<string> deepenNots, string agent, string clientSID) {
		this.wantIds = Objects.RequireNonNull<Set<ObjectId>>(wantIds);
		this.depth = depth;
		this.clientShallowCommits = Objects.RequireNonNull<Set<ObjectId>>(clientShallowCommits);
		this.filterSpec = Objects.RequireNonNull<global::NGit.Transport.FilterSpec>(filterSpec);
		this.clientCapabilities = Objects.RequireNonNull<Set<string>>(clientCapabilities);
		this.deepenSince = deepenSince;
		this.deepenNots = Objects.RequireNonNull<List<string>>(deepenNots);
		this.agent = agent;
		this.clientSID = clientSID;
	}

	/// <summary>Get object ids in the "want" lines</summary>
	/// <value>object ids in the "want" (and "want-ref") lines of the request</value>
	internal virtual Set<ObjectId> WantIds => wantIds;

	/// <summary>Get the depth set in a "deepen" line</summary>
	/// <value>the depth set in a "deepen" line. 0 by default.</value>
	internal virtual int Depth => depth;

	/// <summary>
	/// Shallow commits the client already has.
	///
	/// These are sent by the client in "shallow" request lines.
	/// </summary>
	/// <value>set of commits the client has declared as shallow.</value>
	internal virtual Set<ObjectId> ClientShallowCommits => clientShallowCommits;

	/// <summary>Get the filter spec given in a "filter" line</summary>
	/// <value>the filter spec given in a "filter" line</value>
	internal virtual global::NGit.Transport.FilterSpec FilterSpec => filterSpec;

	/// <summary>
	/// Capabilities that the client wants enabled from the server.
	///
	/// Capabilities are options that tune the expected response from the server,
	/// like "thin-pack", "no-progress" or "ofs-delta". This list should be a
	/// subset of the capabilities announced by the server in its first response.
	///
	/// These options are listed and well-defined in the git protocol
	/// specification.
	///
	/// The agent capability is not included in this set. It can be retrieved via
	/// <c>getAgent()</c>.
	/// </summary>
	/// <value>
	/// capabilities sent by the client (excluding the "agent"
	///         capability)
	/// </value>
	internal virtual Set<string> ClientCapabilities => clientCapabilities;

	/// <summary>
	/// The value in a "deepen-since" line in the request, indicating the
	/// timestamp where to stop fetching/cloning.
	/// </summary>
	/// <value>
	/// timestamp in seconds since the epoch, where to stop the shallow
	///         fetch/clone. Defaults to 0 if not set in the request.
	/// </value>
	internal virtual int DeepenSince => deepenSince;

	/// <summary>Get refs received in "deepen-not" lines</summary>
	/// <value>refs received in "deepen-not" lines.</value>
	internal virtual List<string> DeepenNots => deepenNots;

	/// <summary>Get string identifying the agent</summary>
	/// <value>
	/// string identifying the agent (as sent in the request body by the
	///         client)
	/// </value>
	internal virtual string Agent => agent;

	/// <summary>Get string identifying the client session ID</summary>
	/// <value>
	/// string identifying the client session ID (as sent in the request
	///         body by the client)
	/// </value>
	internal virtual string ClientSID => clientSID;
}
