/*
 * Copyright (C) 2008, 2013 Google Inc.
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, 2022 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>Wire constants for the native Git protocol.</summary>
public sealed class GitProtocolConstants {
	/// <summary>Include tags if we are also including the referenced objects.</summary>
	public const string OPTION_INCLUDE_TAG = "include-tag";

	//$NON-NLS-1$
	/// <summary>Multi-ACK support for improved negotiation.</summary>
	public const string OPTION_MULTI_ACK = "multi_ack";

	//$NON-NLS-1$
	/// <summary>Multi-ACK detailed support for improved negotiation.</summary>
	public const string OPTION_MULTI_ACK_DETAILED = "multi_ack_detailed";

	//$NON-NLS-1$
	/// <summary>The client supports packs with deltas but not their bases.</summary>
	public const string OPTION_THIN_PACK = "thin-pack";

	//$NON-NLS-1$
	/// <summary>The client supports using the side-band for progress messages.</summary>
	public const string OPTION_SIDE_BAND = "side-band";

	//$NON-NLS-1$
	/// <summary>The client supports using the 64K side-band for progress messages.</summary>
	public const string OPTION_SIDE_BAND_64K = "side-band-64k";

	//$NON-NLS-1$
	/// <summary>The client supports packs with OFS deltas.</summary>
	public const string OPTION_OFS_DELTA = "ofs-delta";

	//$NON-NLS-1$
	/// <summary>The client supports shallow fetches.</summary>
	public const string OPTION_SHALLOW = "shallow";

	//$NON-NLS-1$
	/// <summary>
	/// The client wants the "deepen" command to be interpreted as relative to
	/// the client's shallow commits.
	/// </summary>
	public const string OPTION_DEEPEN_RELATIVE = "deepen-relative";

	//$NON-NLS-1$
	/// <summary>The client does not want progress messages and will ignore them.</summary>
	public const string OPTION_NO_PROGRESS = "no-progress";

	//$NON-NLS-1$
	/// <summary>The client supports receiving a pack before it has sent "done".</summary>
	public const string OPTION_NO_DONE = "no-done";

	//$NON-NLS-1$
	/// <summary>
	/// The client supports fetching objects at the tip of any ref, even if not
	/// advertised.
	/// </summary>
	public const string OPTION_ALLOW_TIP_SHA1_IN_WANT = "allow-tip-sha1-in-want";

	//$NON-NLS-1$
	/// <summary>
	/// The client supports fetching objects that are reachable from a tip of a
	/// ref that is allowed to fetch.
	/// </summary>
	public const string OPTION_ALLOW_REACHABLE_SHA1_IN_WANT = "allow-reachable-sha1-in-want";

	//$NON-NLS-1$
	/// <summary>Symbolic reference support for better negotiation.</summary>
	public const string OPTION_SYMREF = "symref";

	//$NON-NLS-1$
	/// <summary>The client will send a push certificate.</summary>
	public const string OPTION_PUSH_CERT = "push-cert";

	//$NON-NLS-1$
	/// <summary>The client specified a filter expression.</summary>
	public const string OPTION_FILTER = "filter";

	//$NON-NLS-1$
	/// <summary>The client specified a want-ref expression.</summary>
	public const string OPTION_WANT_REF = "want-ref";

	//$NON-NLS-1$
	/// <summary>
	/// The client requested that the whole response be multiplexed, with
	/// each non-flush and non-delim pkt prefixed by a sideband designator.
	/// </summary>
	public const string OPTION_SIDEBAND_ALL = "sideband-all";

	//$NON-NLS-1$
	/// <summary>The server waits for client to send "done" before sending any packs back.</summary>
	public const string OPTION_WAIT_FOR_DONE = "wait-for-done";

	//$NON-NLS-1$
	/// <summary>
	/// The client supports atomic pushes. If this option is used, the server
	/// will update all refs within one atomic transaction.
	/// </summary>
	public const string CAPABILITY_ATOMIC = "atomic";

	//$NON-NLS-1$
	/// <summary>The client expects less noise, e.g. no progress.</summary>
	public const string CAPABILITY_QUIET = "quiet";

	//$NON-NLS-1$
	/// <summary>The client expects a status report after the server processes the pack.</summary>
	public const string CAPABILITY_REPORT_STATUS = "report-status";

	//$NON-NLS-1$
	/// <summary>The server supports deleting refs.</summary>
	public const string CAPABILITY_DELETE_REFS = "delete-refs";

	//$NON-NLS-1$
	/// <summary>The server supports packs with OFS deltas.</summary>
	public const string CAPABILITY_OFS_DELTA = "ofs-delta";

	//$NON-NLS-1$
	/// <summary>The client supports using the 64K side-band for progress messages.</summary>
	public const string CAPABILITY_SIDE_BAND_64K = "side-band-64k";

	//$NON-NLS-1$
	/// <summary>The server allows recording of push certificates.</summary>
	public const string CAPABILITY_PUSH_CERT = "push-cert";

	//$NON-NLS-1$
	/// <summary>Implementation name and version of the client or server.</summary>
	public const string OPTION_AGENT = "agent";

	//$NON-NLS-1$
	/// <summary>The server supports the receiving of push options.</summary>
	public const string CAPABILITY_PUSH_OPTIONS = "push-options";

	//$NON-NLS-1$
	/// <summary>The server supports the client specifying ref names.</summary>
	public const string CAPABILITY_REF_IN_WANT = "ref-in-want";

	//$NON-NLS-1$
	/// <summary>The server supports arbitrary options</summary>
	public const string CAPABILITY_SERVER_OPTION = "server-option";

	//$NON-NLS-1$
	/// <summary>The server supports the receiving of shallow options.</summary>
	public const string CAPABILITY_SHALLOW = "shallow";

	//$NON-NLS-1$
	/// <summary>Option for passing application-specific options to the server.</summary>
	public const string OPTION_SERVER_OPTION = "server-option";

	//$NON-NLS-1$
	/// <summary>Option for passing client session ID to the server.</summary>
	public const string OPTION_SESSION_ID = "session-id";

	//$NON-NLS-1$
	/// <summary>The server supports listing refs using protocol v2.</summary>
	public const string COMMAND_LS_REFS = "ls-refs";

	//$NON-NLS-1$
	/// <summary>The server supports fetch using protocol v2.</summary>
	public const string COMMAND_FETCH = "fetch";

	//$NON-NLS-1$
	/// <summary>The server supports the object-info capability.</summary>
	public const string COMMAND_OBJECT_INFO = "object-info";

	//$NON-NLS-1$
	/// <summary>
	/// HTTP header to set by clients to request a specific git protocol version
	/// in the HTTP transport.
	/// </summary>
	public const string PROTOCOL_HEADER = "Git-Protocol";

	//$NON-NLS-1$
	/// <summary>
	/// Environment variable to set by clients to request a specific git protocol
	/// in the file:// and ssh:// transports.
	/// </summary>
	public const string PROTOCOL_ENVIRONMENT_VARIABLE = "GIT_PROTOCOL";

	//$NON-NLS-1$
	/// <summary>
	/// Protocol V2 ref advertisement attribute containing the peeled object id
	/// for annotated tags.
	/// </summary>
	public const string REF_ATTR_PEELED = "peeled:";

	//$NON-NLS-1$
	/// <summary>
	/// Protocol V2 ref advertisement attribute containing the name of the ref
	/// for symbolic refs.
	/// </summary>
	public const string REF_ATTR_SYMREF_TARGET = "symref-target:";

	//$NON-NLS-1$
	/// <summary>Protocol V2 acknowledgments section header.</summary>
	public const string SECTION_ACKNOWLEDGMENTS = "acknowledgments";

	//$NON-NLS-1$
	/// <summary>Protocol V2 packfile section header.</summary>
	public const string SECTION_PACKFILE = "packfile";

	//$NON-NLS-1$
	/// <summary>Protocol V2 shallow-info section header.</summary>
	public const string SECTION_SHALLOW_INFO = "shallow-info";

	//$NON-NLS-1$
	/// <summary>
	/// Protocol announcement for protocol version 1. This is the same as V0,
	/// except for this initial line.
	/// </summary>
	public const string VERSION_1 = "version 1";

	//$NON-NLS-1$
	/// <summary>Protocol announcement for protocol version 2.</summary>
	public const string VERSION_2 = "version 2";

	//$NON-NLS-1$
	/// <summary>Protocol request for protocol version 2.</summary>
	public const string VERSION_2_REQUEST = "version=2";

	//$NON-NLS-1$
	/// <summary>The flush packet.</summary>
	public const string PACKET_FLUSH = "0000";

	//$NON-NLS-1$
	/// <summary>
	/// An alias for <see cref="GitProtocolConstants.PACKET_FLUSH"/>. "Flush" is the name used in the C git
	/// documentation; the Java implementation calls this "end" in several
	/// places.
	/// </summary>
	public const string PACKET_END = "0000";

	/// <summary>The delimiter packet in protocol V2.</summary>
	public const string PACKET_DELIM = "0001";

	//$NON-NLS-1$
	/// <summary>A "deepen" packet beginning.</summary>
	public const string PACKET_DEEPEN = "deepen ";

	//$NON-NLS-1$
	/// <summary>A "deepen-not" packet beginning.</summary>
	public const string PACKET_DEEPEN_NOT = "deepen-not ";

	//$NON-NLS-1$
	/// <summary>A "deepen-since" packet beginning.</summary>
	public const string PACKET_DEEPEN_SINCE = "deepen-since ";

	//$NON-NLS-1$
	/// <summary>An "ACK" packet beginning.</summary>
	public const string PACKET_ACK = "ACK ";

	//$NON-NLS-1$
	/// <summary>A "done" packet beginning.</summary>
	public const string PACKET_DONE = "done";

	//$NON-NLS-1$
	/// <summary>A "ERR" packet beginning.</summary>
	public const string PACKET_ERR = "ERR ";

	//$NON-NLS-1$
	/// <summary>A "have" packet beginning.</summary>
	public const string PACKET_HAVE = "have ";

	//$NON-NLS-1$
	/// <summary>A "shallow" packet beginning.</summary>
	public const string PACKET_SHALLOW = "shallow ";

	/// <summary>A "shallow" packet beginning.</summary>
	public const string PACKET_UNSHALLOW = "unshallow ";

	//$NON-NLS-1$
	/// <summary>A "want" packet beginning.</summary>
	public const string PACKET_WANT = "want ";

	//$NON-NLS-1$
	/// <summary>A "want-ref" packet beginning.</summary>
	public const string PACKET_WANT_REF = "want-ref ";

	internal class MultiAck : Sharpen.Enum {
		public static readonly MultiAck OFF = (MultiAck)new MultiAck().Init("OFF", 0);

		public static readonly MultiAck CONTINUE = (MultiAck)new MultiAck().Init("CONTINUE", 1);

		public static readonly MultiAck DETAILED = (MultiAck)new MultiAck().Init("DETAILED", 2);

		private static readonly MultiAck[] values_ = { OFF, CONTINUE, DETAILED };

		public static MultiAck[] Values() {
			return (MultiAck[])values_.Clone();
		}

		public static MultiAck ValueOf(string name) {
			return (MultiAck)Sharpen.Enum.ValueOf(typeof(MultiAck), name);
		}
	}

	private GitProtocolConstants() {
	}
}
