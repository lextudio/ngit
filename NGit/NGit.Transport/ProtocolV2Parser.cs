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
using Constants = NGit.Constants;
using InvalidObjectIdException = NGit.Errors.InvalidObjectIdException;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using PackProtocolException = NGit.Errors.PackProtocolException;
using Repository = NGit.Repository;

/// <summary>
/// Parse the incoming git protocol lines from the wire and translate them into a
/// Request object.
///
/// It requires a transferConfig object to know what the server supports (e.g.
/// ref-in-want and/or filters).
/// </summary>
internal sealed class ProtocolV2Parser {
	private readonly TransferConfig transferConfig;

	internal ProtocolV2Parser(TransferConfig transferConfig) {
		this.transferConfig = transferConfig;
	}

	/*
	 * Read lines until DELIM or END, calling the appropiate consumer.
	 *
	 * Returns the last read line (so caller can check if there is more to read
	 * in the line).
	 */
	private static string ConsumeCapabilities(PacketLineIn pckIn, Consumer<string> serverOptionConsumer, Consumer<string> agentConsumer, Consumer<string> clientSIDConsumer) {
		string serverOptionPrefix = GitProtocolConstants.OptionServerOption + '=';
		string agentPrefix = GitProtocolConstants.OptionAgent + '=';
		string clientSIDPrefix = GitProtocolConstants.OptionSessionId + '=';
		string line = pckIn.ReadString();
		while (!PacketLineIn.IsDelimiter(line) && !PacketLineIn.IsEnd(line)) {
			if (line.StartsWithOrdinal(serverOptionPrefix)) {
				serverOptionConsumer.Accept(line.Substring(serverOptionPrefix.Length));
			}
			else if (line.StartsWithOrdinal(agentPrefix)) {
				agentConsumer.Accept(line.Substring(agentPrefix.Length));
			}
			else if (line.StartsWithOrdinal(clientSIDPrefix)) {
				clientSIDConsumer.Accept(line.Substring(clientSIDPrefix.Length));
			}
			else {
				// Unrecognized capability. Ignore it.
			}
			line = pckIn.ReadString();
		}
		return line;
	}

	/// <summary>
	/// Parse the incoming fetch request arguments from the wire. The caller must
	/// be sure that what is comings is a fetch request before coming here.
	/// </summary>
	/// <param name="pckIn">incoming lines</param>
	/// <returns>
	/// A FetchV2Request populated with information received from the
	///         wire.
	/// </returns>
	/// <exception cref="PackProtocolException">
	/// incompatible options, wrong type of arguments or other issues
	///             where the request breaks the protocol.
	/// </exception>
	/// <exception cref="System.IO.IOException">an IO error prevented reading the incoming message.</exception>
	internal FetchV2Request ParseFetchRequest(PacketLineIn pckIn) {
		FetchV2Request.Builder reqBuilder = FetchV2Request.DoBuilder();
		// Packs are always sent multiplexed and using full 64K
		// lengths.
		reqBuilder.AddClientCapability(GitProtocolConstants.OptionSideBand64k);
		string line = ConsumeCapabilities(pckIn, new ConsumerLambda<string>((serverOption) => reqBuilder.AddServerOption(serverOption)), new ConsumerLambda<string>((agent) => reqBuilder.SetAgent(agent)), new ConsumerLambda<string>((clientSID) => reqBuilder.SetClientSID(clientSID)));
		if (PacketLineIn.IsEnd(line)) {
			return reqBuilder.Build();
		}
		if (!PacketLineIn.IsDelimiter(line)) {
			throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unexpectedPacketLine, line));
		}
		bool filterReceived = false;
		foreach (string line2 in pckIn.ReadStrings()) {
			if (line2.StartsWithOrdinal(GitProtocolConstants.PacketWant)) {
				reqBuilder.AddWantId(ObjectId.FromString(line2.Substring(GitProtocolConstants.PacketWant.Length)));
			}
			else if (transferConfig.IsAllowRefInWant && line2.StartsWithOrdinal(GitProtocolConstants.PacketWantRef)) {
				string refName = line2.Substring(GitProtocolConstants.PacketWantRef.Length);
				if (!IsValidRefName(refName)) {
					throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidRefName, refName));
				}
				reqBuilder.AddWantedRef(refName);
			}
			else if (line2.StartsWithOrdinal(GitProtocolConstants.PacketHave)) {
				reqBuilder.AddPeerHas(ObjectId.FromString(line2.Substring(GitProtocolConstants.PacketHave.Length)));
			}
			else if (line2.Equals(GitProtocolConstants.PacketDone)) {
				reqBuilder.SetDoneReceived();
			}
			else if (line2.Equals(GitProtocolConstants.OptionWaitForDone)) {
				reqBuilder.SetWaitForDone();
			}
			else if (line2.Equals(GitProtocolConstants.OptionThinPack)) {
				reqBuilder.AddClientCapability(GitProtocolConstants.OptionThinPack);
			}
			else if (line2.Equals(GitProtocolConstants.OptionNoProgress)) {
				reqBuilder.AddClientCapability(GitProtocolConstants.OptionNoProgress);
			}
			else if (line2.Equals(GitProtocolConstants.OptionIncludeTag)) {
				reqBuilder.AddClientCapability(GitProtocolConstants.OptionIncludeTag);
			}
			else if (line2.Equals(GitProtocolConstants.OptionOfsDelta)) {
				reqBuilder.AddClientCapability(GitProtocolConstants.OptionOfsDelta);
			}
			else if (line2.StartsWithOrdinal(GitProtocolConstants.PacketShallow)) {
				reqBuilder.AddClientShallowCommit(ObjectId.FromString(line2.Substring(GitProtocolConstants.PacketShallow.Length)));
			}
			else if (line2.StartsWithOrdinal(GitProtocolConstants.PacketDeepen)) {
				int parsedDepth = Integer.ParseInt(line2.Substring(GitProtocolConstants.PacketDeepen.Length));
				if (parsedDepth <= 0) {
					throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidDepth, Integer.ValueOf(parsedDepth)));
				}
				if (reqBuilder.DeepenSince != 0) {
					throw new PackProtocolException(JGitText.Get().deepenSinceWithDeepen);
				}
				if (reqBuilder.HasDeepenNots()) {
					throw new PackProtocolException(JGitText.Get().deepenNotWithDeepen);
				}
				reqBuilder.SetDepth(parsedDepth);
			}
			else if (line2.StartsWithOrdinal(GitProtocolConstants.PacketDeepenNot)) {
				reqBuilder.AddDeepenNot(line2.Substring(GitProtocolConstants.PacketDeepenNot.Length));
				if (reqBuilder.Depth != 0) {
					throw new PackProtocolException(JGitText.Get().deepenNotWithDeepen);
				}
			}
			else if (line2.Equals(GitProtocolConstants.OptionDeepenRelative)) {
				reqBuilder.AddClientCapability(GitProtocolConstants.OptionDeepenRelative);
			}
			else if (line2.StartsWithOrdinal(GitProtocolConstants.PacketDeepenSince)) {
				int ts = Integer.ParseInt(line2.Substring(GitProtocolConstants.PacketDeepenSince.Length));
				if (ts <= 0) {
					throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidTimestamp, line2));
				}
				if (reqBuilder.Depth != 0) {
					throw new PackProtocolException(JGitText.Get().deepenSinceWithDeepen);
				}
				reqBuilder.SetDeepenSince(ts);
			}
			else if (transferConfig.IsAllowFilter && line2.StartsWithOrdinal(GitProtocolConstants.OptionFilter + ' ')) {
				if (filterReceived) {
					throw new PackProtocolException(JGitText.Get().tooManyFilters);
				}
				filterReceived = true;
				reqBuilder.SetFilterSpec(FilterSpec.FromFilterLine(line2.Substring(GitProtocolConstants.OptionFilter.Length + 1)));
			}
			else if (transferConfig.IsAllowSidebandAll && line2.Equals(GitProtocolConstants.OptionSidebandAll)) {
				reqBuilder.SetSidebandAll(true);
			}
			else if (line2.StartsWithOrdinal("packfile-uris ")) {
				//$NON-NLS-1$
				foreach (string s in line2.Substring(14).SplitRegex(",")) {
					//$NON-NLS-1$
					reqBuilder.AddPackfileUriProtocol(s);
				}
			}
			else {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unexpectedPacketLine, line2));
			}
		}
		return reqBuilder.Build();
	}

	/// <summary>
	/// Parse the incoming ls-refs request arguments from the wire. This is meant
	/// for calling immediately after the caller has consumed a "command=ls-refs"
	/// line indicating the beginning of a ls-refs request.
	///
	/// The incoming PacketLineIn is consumed until an END line, but the caller
	/// is responsible for closing it (if needed)
	/// </summary>
	/// <param name="pckIn">incoming lines. This method will read until an END line.</param>
	/// <returns>a LsRefsV2Request object with the data received in the wire.</returns>
	/// <exception cref="PackProtocolException">for inconsistencies in the protocol (e.g. unexpected lines)</exception>
	/// <exception cref="System.IO.IOException">
	/// reporting problems reading the incoming messages from the
	///             wire
	/// </exception>
	internal LsRefsV2Request ParseLsRefsRequest(PacketLineIn pckIn) {
		LsRefsV2Request.Builder builder = LsRefsV2Request.DoBuilder();
		List<string> prefixes = new ArrayList<string>();
		string line = ConsumeCapabilities(pckIn, new ConsumerLambda<string>((serverOption) => builder.AddServerOption(serverOption)), new ConsumerLambda<string>((agent) => builder.SetAgent(agent)), new ConsumerLambda<string>((clientSID) => builder.SetClientSID(clientSID)));
		if (PacketLineIn.IsEnd(line)) {
			return builder.Build();
		}
		if (!PacketLineIn.IsDelimiter(line)) {
			throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unexpectedPacketLine, line));
		}
		foreach (string line2 in pckIn.ReadStrings()) {
			if (line2.Equals("peel")) {
				//$NON-NLS-1$
				builder.SetPeel(true);
			}
			else if (line2.Equals("symrefs")) {
				//$NON-NLS-1$
				builder.SetSymrefs(true);
			}
			else if (line2.StartsWithOrdinal("ref-prefix ")) {
				//$NON-NLS-1$
				string prefix = line2.Substring("ref-prefix ".Length);
				//$NON-NLS-1$
				if (!IsValidRefPrefix(prefix)) {
					throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidRefName, prefix));
				}
				prefixes.Add(prefix);
			}
			else {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unexpectedPacketLine, line2));
			}
		}
		return builder.SetRefPrefixes(prefixes).Build();
	}

	private static bool IsValidRefPrefix(string prefix) {
		if (prefix.IsEmpty()) {
			return true;
		}
		string refName = prefix.EndsWithOrdinal("/") ? prefix + "x" : prefix + "/x";
		//$NON-NLS-1$
		return Repository.IsValidRefName(refName);
	}

	private static bool IsValidRefName(string name) {
		return Constants.Head.Equals(name) || Repository.IsValidRefName(name);
	}

	internal ObjectInfoRequest ParseObjectInfoRequest(PacketLineIn pckIn) {
		ObjectInfoRequest.Builder builder = ObjectInfoRequest.DoBuilder();
		List<ObjectId> objectIDs = new ArrayList<ObjectId>();
		string line = pckIn.ReadString();
		if (PacketLineIn.IsEnd(line)) {
			return builder.Build();
		}
		if (!PacketLineIn.IsDelimiter(line)) {
			throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unexpectedPacketLine, line));
		}
		line = pckIn.ReadString();
		if (!line.Equals("size")) {
			//$NON-NLS-1$
			throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unexpectedPacketLine, line));
		}
		foreach (string line2 in pckIn.ReadStrings()) {
			if (!line2.StartsWithOrdinal("oid ")) {
				//$NON-NLS-1$
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unexpectedPacketLine, line2));
			}
			string oidStr = line2.Substring("oid ".Length);
			//$NON-NLS-1$
			try {
				objectIDs.Add(ObjectId.FromString(oidStr));
			}
			catch (InvalidObjectIdException e) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidObject, oidStr), e);
			}
		}
		return builder.SetObjectIDs(objectIDs).Build();
	}
}
