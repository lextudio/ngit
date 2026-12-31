/*
 * Copyright (C) 2008, 2010 Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, 2020 Shawn O. Pearce <spearce@spearce.org> and others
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
using IRef = NGit.IRef;
using InterruptTimer = NGit.Util.Io.InterruptTimer;
using InvalidObjectIdException = NGit.Errors.InvalidObjectIdException;
using JGitText = NGit.Internal.JGitText;
using NoRemoteRepositoryException = NGit.Errors.NoRemoteRepositoryException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PackProtocolException = NGit.Errors.PackProtocolException;
using RemoteRepositoryException = NGit.Errors.RemoteRepositoryException;
using Repository = NGit.Repository;
using StringUtils = NGit.Util.StringUtils;
using SymbolicRef = NGit.SymbolicRef;
using TimeoutInputStream = NGit.Util.Io.TimeoutInputStream;
using TimeoutOutputStream = NGit.Util.Io.TimeoutOutputStream;
using TransportException = NGit.Errors.TransportException;

/// <summary>
/// Base helper class for pack-based operations implementations. Provides partial
/// implementation of pack-protocol - refs advertising and capabilities support,
/// and some other helper methods.
/// </summary>
/// <seealso cref="BasePackFetchConnection"/>
/// <seealso cref="BasePackPushConnection"/>
public abstract class BasePackConnection : BaseConnection {
	/// <summary>The capability prefix for a symlink</summary>
	[Sharpen.JavaName("CAPABILITY_SYMREF_PREFIX")] protected internal const string CapabilitySymrefPrefix = "symref=";

	//$NON-NLS-1$
	/// <summary>The repository this transport fetches into, or pushes out of.</summary>
	protected internal readonly Repository local;

	/// <summary>Remote repository location.</summary>
	protected internal readonly URIish uri;

	/// <summary>A transport connected to <see cref="BasePackConnection.uri"/>.</summary>
	protected internal readonly Transport transport;

	/// <summary>Low-level input stream, if a timeout was configured.</summary>
	protected internal TimeoutInputStream timeoutIn;

	/// <summary>Low-level output stream, if a timeout was configured.</summary>
	protected internal TimeoutOutputStream timeoutOut;

	/// <summary>
	/// Timer to manage <see cref="BasePackConnection.timeoutIn"/> and
	/// <see cref="BasePackConnection.timeoutOut"/>.
	/// </summary>
	private InterruptTimer myTimer;

	/// <summary>Input stream reading from the remote.</summary>
	protected internal InputStream @in;

	/// <summary>Output stream sending to the remote.</summary>
	protected internal OutputStream @out;

	/// <summary>Packet line decoder around <see cref="BasePackConnection.@in"/>.</summary>
	protected internal PacketLineIn pckIn;

	/// <summary>Packet line encoder around <see cref="BasePackConnection.@out"/>.</summary>
	protected internal PacketLineOut pckOut;

	/// <summary>
	/// Send <see cref="PacketLineOut.End"/> before closing
	/// <see cref="BasePackConnection.@out"/>?
	/// </summary>
	protected internal bool outNeedsEnd;

	/// <summary>True if this is a stateless RPC connection.</summary>
	protected internal bool statelessRPC;

	/// <summary>Capability tokens advertised by the remote side.</summary>
	private readonly Map<string, string> remoteCapabilities = new HashMap<string, string>();

	/// <summary>Extra objects the remote has, but which aren't offered as refs.</summary>
	protected internal readonly Set<ObjectId> additionalHaves = new HashSet<ObjectId>();

	private TransferConfig.ProtocolVersion protocol = TransferConfig.ProtocolVersion.V0;

	internal BasePackConnection(IPackTransport packTransport) {
		transport = (Transport)packTransport;
		local = transport.local;
		uri = transport.uri;
	}

	internal virtual TransferConfig.ProtocolVersion ProtocolVersion {
		get {
			return protocol;
		}
		set {
			this.protocol = value;
		}
	}

	/// <summary>Configure this connection with the directional pipes.</summary>
	/// <param name="myIn">
	/// input stream to receive data from the peer. Caller must ensure
	///            the input is buffered, otherwise read performance may suffer.
	/// </param>
	/// <param name="myOut">
	/// output stream to transmit data to the peer. Caller must ensure
	///            the output is buffered, otherwise write performance may
	///            suffer.
	/// </param>
	protected internal void Init(InputStream myIn, OutputStream myOut) {
		int timeout = transport.Timeout;
		if (timeout > 0) {
			Thread caller = Thread.CurrentThread();
			if (myTimer == null) {
				myTimer = new InterruptTimer(caller.GetName() + "-Timer");
				//$NON-NLS-1$
			}
			timeoutIn = new TimeoutInputStream(myIn, myTimer);
			timeoutOut = new TimeoutOutputStream(myOut, myTimer);
			timeoutIn.Timeout = timeout * 1000;
			timeoutOut.Timeout = timeout * 1000;
			myIn = timeoutIn;
			myOut = timeoutOut;
		}
		@in = myIn;
		@out = myOut;
		pckIn = new PacketLineIn(@in);
		pckOut = new PacketLineOut(@out);
		outNeedsEnd = true;
	}

	/// <summary>Reads the advertised references through the initialized stream.</summary>
	/// <returns>
	/// <c>true</c> if the refs were read; <c>false</c> otherwise
	///         indicating that <see cref="BasePackConnection.LsRefs"/> must be called
	/// </returns>
	/// <exception cref="TransportException">the reference list could not be scanned.</exception>
	/// <remarks>
	/// <para>
	/// Subclass implementations may call this method only after setting up the
	/// input and output streams with <see cref="BasePackConnection.Init"/>.
	/// </para><para>
	/// If any errors occur, this connection is automatically closed by invoking
	/// <c>close()</c> and the exception is wrapped (if necessary) and thrown
	/// as a <see cref="TransportException"/>.</para>
	/// </remarks>
	protected internal virtual bool ReadAdvertisedRefs() {
		try {
			return ReadAdvertisedRefsImpl();
		}
		catch (TransportException err) {
			Close();
			throw err;
		}
		catch (System.IO.IOException err) {
			Close();
			throw new TransportException(err.Message, err);
		}
		catch (System.Exception err) when (Sharpen.Throwables.IsRuntime(err)) {
			Close();
			throw new TransportException(err.Message, err);
		}
	}

	private string ReadLine() {
		string line = pckIn.ReadString();
		if (PacketLineIn.IsEnd(line)) {
			return null;
		}
		if (line.StartsWithOrdinal("ERR ")) {
			//$NON-NLS-1$
			// This is a customized remote service error.
			// Users should be informed about it.
			throw new RemoteRepositoryException(uri, line.Substring(4));
		}
		return line;
	}

	private bool ReadAdvertisedRefsImpl() {
		Map<string, IRef> avail = new LinkedHashMap<string, IRef>();
		Map<string, string> symRefs = new LinkedHashMap<string, string>();
		for (bool first = true; ; first = false) {
			string line;
			if (first) {
				bool isV1 = false;
				try {
					line = ReadLine();
				}
				catch (System.IO.EndOfStreamException e) {
					throw NoRepository(e);
				}
				if (line != null && GitProtocolConstants.Version1.Equals(line)) {
					// Same as V0, except for this extra line. We shouldn't get
					// it since we never request V1.
					ProtocolVersion = TransferConfig.ProtocolVersion.V0;
					isV1 = true;
					line = ReadLine();
				}
				if (line == null) {
					break;
				}
				int nul = line.IndexOfOrdinal('\u0000');
				if (nul >= 0) {
					// Protocol V0: The first line (if any) may contain
					// "hidden" capability values after a NUL byte.
					foreach (string capability in line.Substring(nul + 1).SplitRegex(" ")) {
						//$NON-NLS-1$
						if (capability.StartsWithOrdinal(CapabilitySymrefPrefix)) {
							string[] parts = capability.Substring(CapabilitySymrefPrefix.Length).SplitRegex(":", 2);
							//$NON-NLS-1$
							if (parts.Length == 2) {
								symRefs.Put(parts[0], parts[1]);
							}
						}
						else {
							AddCapability(capability);
						}
					}
					line = line.SubstringTo(0, nul);
					ProtocolVersion = TransferConfig.ProtocolVersion.V0;
				}
				else if (!isV1 && GitProtocolConstants.Version2.Equals(line)) {
					// Protocol V2: remaining lines are capabilities as
					// key=value pairs
					ProtocolVersion = TransferConfig.ProtocolVersion.V2;
					ReadCapabilitiesV2();
					// Break out here so that stateless RPC transports get a
					// chance to set up the output stream.
					return false;
				}
				else {
					ProtocolVersion = TransferConfig.ProtocolVersion.V0;
				}
			}
			else {
				line = ReadLine();
				if (line == null) {
					break;
				}
			}
			// Expecting to get a line in the form "sha1 refname"
			if (line.Length < 41 || line[40] != ' ') {
				throw InvalidRefAdvertisementLine(line);
			}
			string name = line.SubstringTo(41, line.Length);
			if (first && name.Equals("capabilities^{}")) {
				//$NON-NLS-1$
				// special line from git-receive-pack (protocol V0) to show
				// capabilities when there are no refs to advertise
				continue;
			}
			ObjectId id = ToId(line, line.SubstringTo(0, 40));
			if (name.Equals(".have")) {
				//$NON-NLS-1$
				additionalHaves.Add(id);
			}
			else {
				ProcessLineV1(name, id, avail);
			}
		}
		UpdateWithSymRefs(avail, symRefs);
		Available(avail);
		return true;
	}

	/// <summary>Issue a protocol V2 ls-refs command and read its response.</summary>
	/// <param name="refSpecs">
	/// to produce ref prefixes from if the server supports git
	///            protocol V2
	/// </param>
	/// <param name="additionalPatterns">to use for ref prefixes if the server supports git protocol V2</param>
	/// <exception cref="TransportException">if the command could not be run or its output not be read</exception>
	protected internal virtual void LsRefs(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		try {
			LsRefsImpl(refSpecs, additionalPatterns);
		}
		catch (TransportException err) {
			Close();
			throw err;
		}
		catch (System.IO.IOException err) {
			Close();
			throw new TransportException(err.Message, err);
		}
		catch (System.Exception err) when (Sharpen.Throwables.IsRuntime(err)) {
			Close();
			throw new TransportException(err.Message, err);
		}
	}

	private void LsRefsImpl(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		pckOut.WriteString("command=" + GitProtocolConstants.CommandLsRefs);
		//$NON-NLS-1$
		// Add the user-agent
		string agent = UserAgent.Get();
		if (agent != null && IsCapableOf(GitProtocolConstants.OptionAgent)) {
			pckOut.WriteString(GitProtocolConstants.OptionAgent + '=' + agent);
		}
		pckOut.WriteDelim();
		pckOut.WriteString("peel");
		//$NON-NLS-1$
		pckOut.WriteString("symrefs");
		//$NON-NLS-1$
		foreach (string refPrefix in GetRefPrefixes(refSpecs, additionalPatterns)) {
			pckOut.WriteString("ref-prefix " + refPrefix);
			//$NON-NLS-1$
		}
		pckOut.End();
		outNeedsEnd = false;
		Map<string, IRef> avail = new LinkedHashMap<string, IRef>();
		Map<string, string> symRefs = new LinkedHashMap<string, string>();
		for (; ; ) {
			string line = ReadLine();
			if (line == null) {
				break;
			}
			// Expecting to get a line in the form "sha1 refname"
			if (line.Length < 41 || line[40] != ' ') {
				throw InvalidRefAdvertisementLine(line);
			}
			string name = line.SubstringTo(41, line.Length);
			ObjectId id = ToId(line, line.SubstringTo(0, 40));
			if (name.Equals(".have")) {
				//$NON-NLS-1$
				additionalHaves.Add(id);
			}
			else {
				ProcessLineV2(line, id, name, avail, symRefs);
			}
		}
		UpdateWithSymRefs(avail, symRefs);
		Available(avail);
	}

	private Collection<string> GetRefPrefixes(Collection<RefSpec> refSpecs, params string[] additionalPatterns) {
		if (refSpecs.IsEmpty() && (additionalPatterns == null || additionalPatterns.Length == 0)) {
			return Collections.EmptyList<string>();
		}
		Set<string> patterns = new HashSet<string>();
		if (additionalPatterns != null) {
			Arrays.Stream<string>(additionalPatterns).Filter(new PredicateLambda<string>((a0_) => Objects.NonNull(a0_))).ForEach(new ConsumerLambda<string>((arg0) => patterns.Add(arg0)));
		}
		foreach (RefSpec spec in refSpecs) {
			// TODO: for now we only do protocol V2 for fetch. For push
			// RefSpecs, the logic would need to be different. (At the
			// minimum, take spec.getDestination().)
			string src = spec.Source;
			if (ObjectId.IsId(src)) {
				continue;
			}
			if (spec.IsWildcard()) {
				patterns.Add(src.SubstringTo(0, src.IndexOfOrdinal('*')));
			}
			else {
				patterns.Add(src);
				patterns.Add(Constants.RRefs + src);
				patterns.Add(Constants.RHeads + src);
				patterns.Add(Constants.RTags + src);
			}
		}
		return patterns;
	}

	private void ReadCapabilitiesV2() {
		// In git protocol V2, capabilities are different. If it's a key-value
		// pair, the key may be a command name, and the value a space-separated
		// list of capabilities for that command. We still store it in the same
		// map as for protocol v0/v1. Protocol v2 code has to account for this.
		for (; ; ) {
			string line = ReadLine();
			if (line == null) {
				break;
			}
			AddCapability(line);
		}
	}

	private void AddCapability(string capability) {
		string[] parts = capability.SplitRegex("=", 2);
		//$NON-NLS-1$
		if (parts.Length == 2) {
			remoteCapabilities.Put(parts[0], parts[1]);
		}
		remoteCapabilities.Put(capability, null);
	}

	private ObjectId ToId(string line, string value) {
		try {
			return ObjectId.FromString(value);
		}
		catch (InvalidObjectIdException e) {
			PackProtocolException ppe = InvalidRefAdvertisementLine(line);
			ppe.InitCause(e);
			throw ppe;
		}
	}

	private void ProcessLineV1(string name, ObjectId id, Map<string, IRef> avail) {
		if (name.EndsWithOrdinal("^{}")) {
			//$NON-NLS-1$
			name = name.SubstringTo(0, name.Length - 3);
			IRef prior = avail.Get(name);
			if (prior == null) {
				throw new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().advertisementCameBefore, name, name));
			}
			if (prior.PeeledObjectId != null) {
				throw DuplicateAdvertisement(name + "^{}");
				//$NON-NLS-1$
			}
			avail.Put(name, new ObjectIdRef.PeeledTag(IRef.Storage.Network, name, prior.ObjectId, id));
		}
		else {
			IRef prior = avail.Put(name, new ObjectIdRef.PeeledNonTag(IRef.Storage.Network, name, id));
			if (prior != null) {
				throw DuplicateAdvertisement(name);
			}
		}
	}

	private void ProcessLineV2(string line, ObjectId id, string rest, Map<string, IRef> avail, Map<string, string> symRefs) {
		string[] parts = rest.SplitRegex(" ");
		//$NON-NLS-1$
		string name = parts[0];
		// Two attributes possible, symref-target or peeled
		string symRefTarget = null;
		string peeled = null;
		for (int i = 1; i < parts.Length; i++) {
			if (parts[i].StartsWithOrdinal(GitProtocolConstants.RefAttrSymrefTarget)) {
				if (symRefTarget != null) {
					throw new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().duplicateRefAttribute, line));
				}
				symRefTarget = parts[i].Substring(GitProtocolConstants.RefAttrSymrefTarget.Length);
			}
			else if (parts[i].StartsWithOrdinal(GitProtocolConstants.RefAttrPeeled)) {
				if (peeled != null) {
					throw new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().duplicateRefAttribute, line));
				}
				peeled = parts[i].Substring(GitProtocolConstants.RefAttrPeeled.Length);
			}
			if (peeled != null && symRefTarget != null) {
				break;
			}
		}
		IRef idRef;
		if (peeled != null) {
			idRef = new ObjectIdRef.PeeledTag(IRef.Storage.Network, name, id, ToId(line, peeled));
		}
		else {
			idRef = new ObjectIdRef.PeeledNonTag(IRef.Storage.Network, name, id);
		}
		IRef prior = avail.Put(name, idRef);
		if (prior != null) {
			throw DuplicateAdvertisement(name);
		}
		if (!StringUtils.IsEmptyOrNull(symRefTarget)) {
			symRefs.Put(name, symRefTarget);
		}
	}

	/// <summary>
	/// Updates the given refMap with <see cref="SymbolicRef"/>s defined by the given
	/// symRefs.
	/// </summary>
	/// <param name="refMap">
	/// a non-null, modifiable, Map to update, and the provider of
	///            symref targets.
	/// </param>
	/// <param name="symRefs">a non-null, modifiable, Map of symrefs.</param>
	/// <exception cref="System.NullReferenceException">if refMap or symRefs is null</exception>
	/// <remarks>
	/// <para>
	/// For each entry, symRef, in symRefs, whose value is a key in refMap, adds
	/// a new entry to refMap with that same key and value of a new
	/// <see cref="SymbolicRef"/> with source=symRef.key and
	/// target=refMap.get(symRef.value), then removes that entry from symRefs.
	/// </para><para>
	/// If refMap already contains an entry for symRef.key, it is replaced.
	/// </para>
	/// <para>
	/// For example, given:
	/// </para>
	///
	/// <code>
	/// refMap.put("refs/heads/main", ref);
	/// symRefs.put("HEAD", "refs/heads/main");
	/// </code>
	///
	/// then:
	///
	/// <code>
	/// updateWithSymRefs(refMap, symRefs);
	/// </code>
	///
	/// has the effect of:
	///
	/// <code>
	/// refMap.put("HEAD",
	/// 		new SymbolicRef("HEAD", refMap.get(symRefs.remove("HEAD"))))
	/// </code>
	/// <para>
	/// Any entry in symRefs whose value is not a key in refMap is ignored. Any
	/// circular symRefs are ignored.
	/// </para>
	/// <para>
	/// Upon completion, symRefs will contain only any unresolvable entries.
	/// </para>
	/// </remarks>
	internal static void UpdateWithSymRefs(Map<string, IRef> refMap, Map<string, string> symRefs) {
		bool haveNewRefMapEntries = !refMap.IsEmpty();
		while (!symRefs.IsEmpty() && haveNewRefMapEntries) {
			haveNewRefMapEntries = false;
			Iterator<Map.Entry<string, string>> iterator = symRefs.EntrySet().Iterator();
			while (iterator.HasNext()) {
				Map.Entry<string, string> symRef = iterator.Next();
				if (!symRefs.ContainsKey(symRef.GetValue())) {
					// defer forward reference
					IRef r = refMap.Get(symRef.GetValue());
					if (r != null) {
						refMap.Put(symRef.GetKey(), new SymbolicRef(symRef.GetKey(), r));
						haveNewRefMapEntries = true;
						iterator.Remove();
					}
				}
			}
		}
		// If HEAD is still in the symRefs map here, the real ref was not
		// reported, but we know it must point to the object reported for HEAD.
		// So fill it in in the refMap.
		string headRefName = symRefs.Get(Constants.Head);
		if (headRefName != null && !refMap.ContainsKey(headRefName)) {
			IRef headRef = refMap.Get(Constants.Head);
			if (headRef != null) {
				ObjectId headObj = headRef.ObjectId;
				headRef = new ObjectIdRef.PeeledNonTag(IRef.Storage.Network, headRefName, headObj);
				refMap.Put(headRefName, headRef);
				headRef = new SymbolicRef(Constants.Head, headRef);
				refMap.Put(Constants.Head, headRef);
				symRefs.Remove(Constants.Head);
			}
		}
	}

	/// <summary>
	/// Create an exception to indicate problems finding a remote repository. The
	/// caller is expected to throw the returned exception.
	///
	/// Subclasses may override this method to provide better diagnostics.
	/// </summary>
	/// <param name="cause">root cause exception</param>
	/// <returns>
	/// a TransportException saying a repository cannot be found and
	///         possibly why.
	/// </returns>
	protected internal virtual TransportException NoRepository(System.Exception cause) {
		return new NoRemoteRepositoryException(uri, JGitText.Get().notFound, cause);
	}

	/// <summary>Whether this option is supported</summary>
	/// <param name="option">option string</param>
	/// <returns>whether this option is supported</returns>
	protected internal virtual bool IsCapableOf(string option) {
		return remoteCapabilities.ContainsKey(option);
	}

	/// <summary>Request capability</summary>
	/// <param name="b">buffer</param>
	/// <param name="option">option we want</param>
	/// <returns><c>true</c> if the requested option is supported</returns>
	protected internal virtual bool WantCapability(StringBuilder b, string option) {
		if (!IsCapableOf(option)) {
			return false;
		}
		b.Append(' ');
		b.Append(option);
		return true;
	}

	/// <summary>Return a capability value.</summary>
	/// <param name="option">to get</param>
	/// <returns>the value stored, if any.</returns>
	protected internal virtual string GetCapability(string option) {
		return remoteCapabilities.Get(option);
	}

	/// <summary>Add user agent capability</summary>
	/// <param name="b">a <c>java.lang.StringBuilder</c> object.</param>
	protected internal virtual void AddUserAgentCapability(StringBuilder b) {
		string a = UserAgent.Get();
		if (a != null && remoteCapabilities.Get(GitProtocolConstants.OptionAgent) != null) {
			b.Append(' ').Append(GitProtocolConstants.OptionAgent).Append('=').Append(a);
		}
	}

	public override string PeerUserAgent {
		get {
			string agent = remoteCapabilities.Get(GitProtocolConstants.OptionAgent);
			return agent != null ? agent : base.PeerUserAgent;
		}
	}

	private PackProtocolException DuplicateAdvertisement(string name) {
		return new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().duplicateAdvertisementsOf, name));
	}

	private PackProtocolException InvalidRefAdvertisementLine(string line) {
		return new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().invalidRefAdvertisementLine, line));
	}

	public override void Close() {
		if (@out != null) {
			try {
				if (outNeedsEnd) {
					outNeedsEnd = false;
					pckOut.End();
				}
				@out.Close();
			}
			catch (System.IO.IOException err) {
				// Ignore any close errors.
			}
			finally {
				@out = null;
				pckOut = null;
			}
		}
		if (@in != null) {
			try {
				@in.Close();
			}
			catch (System.IO.IOException err) {
				// Ignore any close errors.
			}
			finally {
				@in = null;
				pckIn = null;
			}
		}
		if (myTimer != null) {
			try {
				myTimer.Terminate();
			}
			finally {
				myTimer = null;
				timeoutIn = null;
				timeoutOut = null;
			}
		}
	}

	/// <summary>Tell the peer we are disconnecting, if it cares to know.</summary>
	protected internal virtual void EndOut() {
		if (outNeedsEnd && @out != null) {
			try {
				outNeedsEnd = false;
				pckOut.End();
			}
			catch (System.IO.IOException e) {
				try {
					@out.Close();
				}
				catch (System.IO.IOException err) {
					// Ignore any close errors.
				}
				finally {
					@out = null;
					pckOut = null;
				}
			}
		}
	}
}
