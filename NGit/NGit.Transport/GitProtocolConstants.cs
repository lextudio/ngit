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
	[Sharpen.JavaName("OPTION_INCLUDE_TAG")] public const string OptionIncludeTag = "include-tag";

	//$NON-NLS-1$
	/// <summary>Multi-ACK support for improved negotiation.</summary>
	[Sharpen.JavaName("OPTION_MULTI_ACK")] public const string OptionMultiAck = "multi_ack";

	//$NON-NLS-1$
	/// <summary>Multi-ACK detailed support for improved negotiation.</summary>
	[Sharpen.JavaName("OPTION_MULTI_ACK_DETAILED")] public const string OptionMultiAckDetailed = "multi_ack_detailed";

	//$NON-NLS-1$
	/// <summary>The client supports packs with deltas but not their bases.</summary>
	[Sharpen.JavaName("OPTION_THIN_PACK")] public const string OptionThinPack = "thin-pack";

	//$NON-NLS-1$
	/// <summary>The client supports using the side-band for progress messages.</summary>
	[Sharpen.JavaName("OPTION_SIDE_BAND")] public const string OptionSideBand = "side-band";

	//$NON-NLS-1$
	/// <summary>The client supports using the 64K side-band for progress messages.</summary>
	[Sharpen.JavaName("OPTION_SIDE_BAND_64K")] public const string OptionSideBand64k = "side-band-64k";

	//$NON-NLS-1$
	/// <summary>The client supports packs with OFS deltas.</summary>
	[Sharpen.JavaName("OPTION_OFS_DELTA")] public const string OptionOfsDelta = "ofs-delta";

	//$NON-NLS-1$
	/// <summary>The client supports shallow fetches.</summary>
	[Sharpen.JavaName("OPTION_SHALLOW")] public const string OptionShallow = "shallow";

	//$NON-NLS-1$
	/// <summary>
	/// The client wants the "deepen" command to be interpreted as relative to
	/// the client's shallow commits.
	/// </summary>
	[Sharpen.JavaName("OPTION_DEEPEN_RELATIVE")] public const string OptionDeepenRelative = "deepen-relative";

	//$NON-NLS-1$
	/// <summary>The client does not want progress messages and will ignore them.</summary>
	[Sharpen.JavaName("OPTION_NO_PROGRESS")] public const string OptionNoProgress = "no-progress";

	//$NON-NLS-1$
	/// <summary>The client supports receiving a pack before it has sent "done".</summary>
	[Sharpen.JavaName("OPTION_NO_DONE")] public const string OptionNoDone = "no-done";

	//$NON-NLS-1$
	/// <summary>
	/// The client supports fetching objects at the tip of any ref, even if not
	/// advertised.
	/// </summary>
	[Sharpen.JavaName("OPTION_ALLOW_TIP_SHA1_IN_WANT")] public const string OptionAllowTipSha1InWant = "allow-tip-sha1-in-want";

	//$NON-NLS-1$
	/// <summary>
	/// The client supports fetching objects that are reachable from a tip of a
	/// ref that is allowed to fetch.
	/// </summary>
	[Sharpen.JavaName("OPTION_ALLOW_REACHABLE_SHA1_IN_WANT")] public const string OptionAllowReachableSha1InWant = "allow-reachable-sha1-in-want";

	//$NON-NLS-1$
	/// <summary>Symbolic reference support for better negotiation.</summary>
	[Sharpen.JavaName("OPTION_SYMREF")] public const string OptionSymref = "symref";

	//$NON-NLS-1$
	/// <summary>The client will send a push certificate.</summary>
	[Sharpen.JavaName("OPTION_PUSH_CERT")] public const string OptionPushCert = "push-cert";

	//$NON-NLS-1$
	/// <summary>The client specified a filter expression.</summary>
	[Sharpen.JavaName("OPTION_FILTER")] public const string OptionFilter = "filter";

	//$NON-NLS-1$
	/// <summary>The client specified a want-ref expression.</summary>
	[Sharpen.JavaName("OPTION_WANT_REF")] public const string OptionWantRef = "want-ref";

	//$NON-NLS-1$
	/// <summary>
	/// The client requested that the whole response be multiplexed, with
	/// each non-flush and non-delim pkt prefixed by a sideband designator.
	/// </summary>
	[Sharpen.JavaName("OPTION_SIDEBAND_ALL")] public const string OptionSidebandAll = "sideband-all";

	//$NON-NLS-1$
	/// <summary>The server waits for client to send "done" before sending any packs back.</summary>
	[Sharpen.JavaName("OPTION_WAIT_FOR_DONE")] public const string OptionWaitForDone = "wait-for-done";

	//$NON-NLS-1$
	/// <summary>
	/// The client supports atomic pushes. If this option is used, the server
	/// will update all refs within one atomic transaction.
	/// </summary>
	[Sharpen.JavaName("CAPABILITY_ATOMIC")] public const string CapabilityAtomic = "atomic";

	//$NON-NLS-1$
	/// <summary>The client expects less noise, e.g. no progress.</summary>
	[Sharpen.JavaName("CAPABILITY_QUIET")] public const string CapabilityQuiet = "quiet";

	//$NON-NLS-1$
	/// <summary>The client expects a status report after the server processes the pack.</summary>
	[Sharpen.JavaName("CAPABILITY_REPORT_STATUS")] public const string CapabilityReportStatus = "report-status";

	//$NON-NLS-1$
	/// <summary>The server supports deleting refs.</summary>
	[Sharpen.JavaName("CAPABILITY_DELETE_REFS")] public const string CapabilityDeleteRefs = "delete-refs";

	//$NON-NLS-1$
	/// <summary>The server supports packs with OFS deltas.</summary>
	[Sharpen.JavaName("CAPABILITY_OFS_DELTA")] public const string CapabilityOfsDelta = "ofs-delta";

	//$NON-NLS-1$
	/// <summary>The client supports using the 64K side-band for progress messages.</summary>
	[Sharpen.JavaName("CAPABILITY_SIDE_BAND_64K")] public const string CapabilitySideBand64k = "side-band-64k";

	//$NON-NLS-1$
	/// <summary>The server allows recording of push certificates.</summary>
	[Sharpen.JavaName("CAPABILITY_PUSH_CERT")] public const string CapabilityPushCert = "push-cert";

	//$NON-NLS-1$
	/// <summary>Implementation name and version of the client or server.</summary>
	[Sharpen.JavaName("OPTION_AGENT")] public const string OptionAgent = "agent";

	//$NON-NLS-1$
	/// <summary>The server supports the receiving of push options.</summary>
	[Sharpen.JavaName("CAPABILITY_PUSH_OPTIONS")] public const string CapabilityPushOptions = "push-options";

	//$NON-NLS-1$
	/// <summary>The server supports the client specifying ref names.</summary>
	[Sharpen.JavaName("CAPABILITY_REF_IN_WANT")] public const string CapabilityRefInWant = "ref-in-want";

	//$NON-NLS-1$
	/// <summary>The server supports arbitrary options</summary>
	[Sharpen.JavaName("CAPABILITY_SERVER_OPTION")] public const string CapabilityServerOption = "server-option";

	//$NON-NLS-1$
	/// <summary>The server supports the receiving of shallow options.</summary>
	[Sharpen.JavaName("CAPABILITY_SHALLOW")] public const string CapabilityShallow = "shallow";

	//$NON-NLS-1$
	/// <summary>Option for passing application-specific options to the server.</summary>
	[Sharpen.JavaName("OPTION_SERVER_OPTION")] public const string OptionServerOption = "server-option";

	//$NON-NLS-1$
	/// <summary>Option for passing client session ID to the server.</summary>
	[Sharpen.JavaName("OPTION_SESSION_ID")] public const string OptionSessionId = "session-id";

	//$NON-NLS-1$
	/// <summary>The server supports listing refs using protocol v2.</summary>
	[Sharpen.JavaName("COMMAND_LS_REFS")] public const string CommandLsRefs = "ls-refs";

	//$NON-NLS-1$
	/// <summary>The server supports fetch using protocol v2.</summary>
	[Sharpen.JavaName("COMMAND_FETCH")] public const string CommandFetch = "fetch";

	//$NON-NLS-1$
	/// <summary>The server supports the object-info capability.</summary>
	[Sharpen.JavaName("COMMAND_OBJECT_INFO")] public const string CommandObjectInfo = "object-info";

	//$NON-NLS-1$
	/// <summary>
	/// HTTP header to set by clients to request a specific git protocol version
	/// in the HTTP transport.
	/// </summary>
	[Sharpen.JavaName("PROTOCOL_HEADER")] public const string ProtocolHeader = "Git-Protocol";

	//$NON-NLS-1$
	/// <summary>
	/// Environment variable to set by clients to request a specific git protocol
	/// in the file:// and ssh:// transports.
	/// </summary>
	[Sharpen.JavaName("PROTOCOL_ENVIRONMENT_VARIABLE")] public const string ProtocolEnvironmentVariable = "GIT_PROTOCOL";

	//$NON-NLS-1$
	/// <summary>
	/// Protocol V2 ref advertisement attribute containing the peeled object id
	/// for annotated tags.
	/// </summary>
	[Sharpen.JavaName("REF_ATTR_PEELED")] public const string RefAttrPeeled = "peeled:";

	//$NON-NLS-1$
	/// <summary>
	/// Protocol V2 ref advertisement attribute containing the name of the ref
	/// for symbolic refs.
	/// </summary>
	[Sharpen.JavaName("REF_ATTR_SYMREF_TARGET")] public const string RefAttrSymrefTarget = "symref-target:";

	//$NON-NLS-1$
	/// <summary>Protocol V2 acknowledgments section header.</summary>
	[Sharpen.JavaName("SECTION_ACKNOWLEDGMENTS")] public const string SectionAcknowledgments = "acknowledgments";

	//$NON-NLS-1$
	/// <summary>Protocol V2 packfile section header.</summary>
	[Sharpen.JavaName("SECTION_PACKFILE")] public const string SectionPackfile = "packfile";

	//$NON-NLS-1$
	/// <summary>Protocol V2 shallow-info section header.</summary>
	[Sharpen.JavaName("SECTION_SHALLOW_INFO")] public const string SectionShallowInfo = "shallow-info";

	//$NON-NLS-1$
	/// <summary>
	/// Protocol announcement for protocol version 1. This is the same as V0,
	/// except for this initial line.
	/// </summary>
	[Sharpen.JavaName("VERSION_1")] public const string Version1 = "version 1";

	//$NON-NLS-1$
	/// <summary>Protocol announcement for protocol version 2.</summary>
	[Sharpen.JavaName("VERSION_2")] public const string Version2 = "version 2";

	//$NON-NLS-1$
	/// <summary>Protocol request for protocol version 2.</summary>
	[Sharpen.JavaName("VERSION_2_REQUEST")] public const string Version2Request = "version=2";

	//$NON-NLS-1$
	/// <summary>The flush packet.</summary>
	[Sharpen.JavaName("PACKET_FLUSH")] public const string PacketFlush = "0000";

	//$NON-NLS-1$
	/// <summary>
	/// An alias for <see cref="GitProtocolConstants.PacketFlush"/>. "Flush" is the name used in the C git
	/// documentation; the Java implementation calls this "end" in several
	/// places.
	/// </summary>
	[Sharpen.JavaName("PACKET_END")] public const string PacketEnd = "0000";

	/// <summary>The delimiter packet in protocol V2.</summary>
	[Sharpen.JavaName("PACKET_DELIM")] public const string PacketDelim = "0001";

	//$NON-NLS-1$
	/// <summary>A "deepen" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_DEEPEN")] public const string PacketDeepen = "deepen ";

	//$NON-NLS-1$
	/// <summary>A "deepen-not" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_DEEPEN_NOT")] public const string PacketDeepenNot = "deepen-not ";

	//$NON-NLS-1$
	/// <summary>A "deepen-since" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_DEEPEN_SINCE")] public const string PacketDeepenSince = "deepen-since ";

	//$NON-NLS-1$
	/// <summary>An "ACK" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_ACK")] public const string PacketAck = "ACK ";

	//$NON-NLS-1$
	/// <summary>A "done" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_DONE")] public const string PacketDone = "done";

	//$NON-NLS-1$
	/// <summary>A "ERR" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_ERR")] public const string PacketErr = "ERR ";

	//$NON-NLS-1$
	/// <summary>A "have" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_HAVE")] public const string PacketHave = "have ";

	//$NON-NLS-1$
	/// <summary>A "shallow" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_SHALLOW")] public const string PacketShallow = "shallow ";

	/// <summary>A "shallow" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_UNSHALLOW")] public const string PacketUnshallow = "unshallow ";

	//$NON-NLS-1$
	/// <summary>A "want" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_WANT")] public const string PacketWant = "want ";

	//$NON-NLS-1$
	/// <summary>A "want-ref" packet beginning.</summary>
	[Sharpen.JavaName("PACKET_WANT_REF")] public const string PacketWantRef = "want-ref ";

	internal class MultiAck : Sharpen.Enum {
		[Sharpen.JavaName("OFF")] public static readonly MultiAck Off = (MultiAck)new MultiAck().Init("OFF", 0);

		[Sharpen.JavaName("CONTINUE")] public static readonly MultiAck Continue = (MultiAck)new MultiAck().Init("CONTINUE", 1);

		[Sharpen.JavaName("DETAILED")] public static readonly MultiAck Detailed = (MultiAck)new MultiAck().Init("DETAILED", 2);

		private static readonly MultiAck[] values_ = { Off, Continue, Detailed };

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
