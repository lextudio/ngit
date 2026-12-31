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
using FirstWant = NGit.Internal.Transport.Parser.FirstWant;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using PackProtocolException = NGit.Errors.PackProtocolException;

/// <summary>
/// Parser for git protocol versions 0 and 1.
///
/// It reads the lines coming through the <see cref="PacketLineIn"/> and builds a
/// <see cref="FetchV0Request"/> object.
///
/// It requires a transferConfig object to know if the server supports filters.
/// </summary>
internal sealed class ProtocolV0Parser {
	private readonly TransferConfig transferConfig;

	internal ProtocolV0Parser(TransferConfig transferConfig) {
		this.transferConfig = transferConfig;
	}

	/// <summary>
	/// Parse an incoming protocol v1 upload request arguments from the wire.
	///
	/// The incoming PacketLineIn is consumed until an END line, but the caller
	/// is responsible for closing it (if needed).
	/// </summary>
	/// <param name="pckIn">incoming lines. This method will read until an END line.</param>
	/// <returns>a FetchV0Request with the data received in the wire.</returns>
	/// <exception cref="PackProtocolException">if a protocol occurred</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal FetchV0Request RecvWants(PacketLineIn pckIn) {
		FetchV0Request.Builder reqBuilder = new FetchV0Request.Builder();
		bool isFirst = true;
		bool filterReceived = false;
		for (; ; ) {
			string line;
			try {
				line = pckIn.ReadString();
			}
			catch (System.IO.EndOfStreamException eof) {
				if (isFirst) {
					break;
				}
				throw eof;
			}
			if (PacketLineIn.IsEnd(line)) {
				break;
			}
			if (line.StartsWithOrdinal(GitProtocolConstants.PACKET_DEEPEN)) {
				int depth = Integer.ParseInt(line.Substring(GitProtocolConstants.PACKET_DEEPEN.Length));
				if (depth <= 0) {
					throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidDepth, Integer.ValueOf(depth)));
				}
				if (reqBuilder.DeepenSince != 0) {
					throw new PackProtocolException(JGitText.Get().deepenSinceWithDeepen);
				}
				if (reqBuilder.HasDeepenNots()) {
					throw new PackProtocolException(JGitText.Get().deepenNotWithDeepen);
				}
				reqBuilder.SetDepth(depth);
				continue;
			}
			if (line.StartsWithOrdinal(GitProtocolConstants.PACKET_DEEPEN_NOT)) {
				reqBuilder.AddDeepenNot(line.Substring(GitProtocolConstants.PACKET_DEEPEN_NOT.Length));
				if (reqBuilder.Depth != 0) {
					throw new PackProtocolException(JGitText.Get().deepenNotWithDeepen);
				}
				continue;
			}
			if (line.StartsWithOrdinal(GitProtocolConstants.PACKET_DEEPEN_SINCE)) {
				// TODO: timestamps should be long
				int ts = Integer.ParseInt(line.Substring(GitProtocolConstants.PACKET_DEEPEN_SINCE.Length));
				if (ts <= 0) {
					throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidTimestamp, line));
				}
				if (reqBuilder.Depth != 0) {
					throw new PackProtocolException(JGitText.Get().deepenSinceWithDeepen);
				}
				reqBuilder.SetDeepenSince(ts);
				continue;
			}
			if (line.StartsWithOrdinal(GitProtocolConstants.PACKET_SHALLOW)) {
				reqBuilder.AddClientShallowCommit(ObjectId.FromString(line.Substring(GitProtocolConstants.PACKET_SHALLOW.Length)));
				continue;
			}
			if (transferConfig.IsAllowFilter && line.StartsWithOrdinal(GitProtocolConstants.OPTION_FILTER + " ")) {
				//$NON-NLS-1$
				string arg = line.Substring(GitProtocolConstants.OPTION_FILTER.Length + 1);
				if (filterReceived) {
					throw new PackProtocolException(JGitText.Get().tooManyFilters);
				}
				filterReceived = true;
				reqBuilder.SetFilterSpec(FilterSpec.FromFilterLine(arg));
				continue;
			}
			if (!line.StartsWithOrdinal(GitProtocolConstants.PACKET_WANT) || line.Length < 45) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedGot, "want", line));
				//$NON-NLS-1$
			}
			if (isFirst) {
				if (line.Length > 45) {
					FirstWant firstLine = FirstWant.FromLine(line);
					reqBuilder.AddClientCapabilities(firstLine.Capabilities);
					reqBuilder.SetAgent(firstLine.Agent);
					reqBuilder.SetClientSID(firstLine.ClientSID);
					line = firstLine.Line;
				}
			}
			reqBuilder.AddWantId(ObjectId.FromString(line.Substring(GitProtocolConstants.PACKET_WANT.Length)));
			isFirst = false;
		}
		return reqBuilder.Build();
	}
}
