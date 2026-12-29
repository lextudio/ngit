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
using InterruptTimer = NGit.Util.Io.InterruptTimer;
using InvalidObjectIdException = NGit.Errors.InvalidObjectIdException;
using JGitText = NGit.Internal.JGitText;
using NoRemoteRepositoryException = NGit.Errors.NoRemoteRepositoryException;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PackProtocolException = NGit.Errors.PackProtocolException;
using Ref = NGit.Ref;
using RemoteRepositoryException = NGit.Errors.RemoteRepositoryException;
using Repository = NGit.Repository;
using StringUtils = NGit.Util.StringUtils;
using SymbolicRef = NGit.SymbolicRef;
using TimeoutInputStream = NGit.Util.Io.TimeoutInputStream;
using TimeoutOutputStream = NGit.Util.Io.TimeoutOutputStream;
using TransportException = NGit.Errors.TransportException;

/*
 * Base helper class for pack-based operations implementations. Provides partial
 * implementation of pack-protocol - refs advertising and capabilities support,
 * and some other helper methods.
 *
 * @see BasePackFetchConnection
 * @see BasePackPushConnection
 */
public abstract class BasePackConnection : BaseConnection {
	/* The capability prefix for a symlink */
	protected internal const string CAPABILITY_SYMREF_PREFIX = "symref=";

	//$NON-NLS-1$
	/* The repository this transport fetches into, or pushes out of. */
	protected internal readonly Repository local;

	/* Remote repository location. */
	protected internal readonly URIish uri;

	/* A transport connected to {@link BasePackConnection#uri}. */
	protected internal readonly Transport transport;

	/* Low-level input stream, if a timeout was configured. */
	protected internal TimeoutInputStream timeoutIn;

	/* Low-level output stream, if a timeout was configured. */
	protected internal TimeoutOutputStream timeoutOut;

	/*
	 * Timer to manage {@link #timeoutIn} and
	 * {@link BasePackConnection#timeoutOut}.
	 */
	private InterruptTimer myTimer;

	/* Input stream reading from the remote. */
	protected internal InputStream @in;

	/* Output stream sending to the remote. */
	protected internal OutputStream @out;

	/* Packet line decoder around {@link BasePackConnection#in}. */
	protected internal PacketLineIn pckIn;

	/* Packet line encoder around {@link BasePackConnection#out}. */
	protected internal PacketLineOut pckOut;

	/*
	 * Send {@link PacketLineOut#end()} before closing
	 * {@link BasePackConnection#out}?
	 */
	protected internal bool outNeedsEnd;

	/* True if this is a stateless RPC connection. */
	protected internal bool statelessRPC;

	/* Capability tokens advertised by the remote side. */
	private readonly Map<string, string> remoteCapabilities = new HashMap<string, string>();

	/* Extra objects the remote has, but which aren't offered as refs. */
	protected internal readonly Set<ObjectId> additionalHaves = new HashSet<ObjectId>();

	private TransferConfig.ProtocolVersion protocol = TransferConfig.ProtocolVersion.V0;

	internal BasePackConnection(PackTransport packTransport) {
		transport = (Transport)packTransport;
		local = transport.local;
		uri = transport.uri;
	}

	internal virtual TransferConfig.ProtocolVersion GetProtocolVersion() {
		return protocol;
	}

	internal virtual void SetProtocolVersion(TransferConfig.ProtocolVersion protocol) {
		this.protocol = protocol;
	}

	/*
	 * Configure this connection with the directional pipes.
	 *
	 * @param myIn
	 *            input stream to receive data from the peer. Caller must ensure
	 *            the input is buffered, otherwise read performance may suffer.
	 * @param myOut
	 *            output stream to transmit data to the peer. Caller must ensure
	 *            the output is buffered, otherwise write performance may
	 *            suffer.
	 */
	protected internal void Init(InputStream myIn, OutputStream myOut) {
		int timeout = transport.GetTimeout();
		if (timeout > 0) {
			Thread caller = Thread.CurrentThread();
			if (myTimer == null) {
				myTimer = new InterruptTimer(caller.GetName() + "-Timer");
				//$NON-NLS-1$
			}
			timeoutIn = new TimeoutInputStream(myIn, myTimer);
			timeoutOut = new TimeoutOutputStream(myOut, myTimer);
			timeoutIn.SetTimeout(timeout * 1000);
			timeoutOut.SetTimeout(timeout * 1000);
			myIn = timeoutIn;
			myOut = timeoutOut;
		}
		@in = myIn;
		@out = myOut;
		pckIn = new PacketLineIn(@in);
		pckOut = new PacketLineOut(@out);
		outNeedsEnd = true;
	}

	/*
	 * Reads the advertised references through the initialized stream.
	 * <p>
	 * Subclass implementations may call this method only after setting up the
	 * input and output streams with {@link #init(InputStream, OutputStream)}.
	 * <p>
	 * If any errors occur, this connection is automatically closed by invoking
	 * {@link #close()} and the exception is wrapped (if necessary) and thrown
	 * as a {@link org.eclipse.jgit.errors.TransportException}.
	 *
	 * @return {@code true} if the refs were read; {@code false} otherwise
	 *         indicating that {@link #lsRefs} must be called
	 *
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the reference list could not be scanned.
	 */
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
		Map<string, Ref> avail = new LinkedHashMap<string, Ref>();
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
				if (line != null && GitProtocolConstants.VERSION_1.Equals(line)) {
					// Same as V0, except for this extra line. We shouldn't get
					// it since we never request V1.
					SetProtocolVersion(TransferConfig.ProtocolVersion.V0);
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
						if (capability.StartsWithOrdinal(CAPABILITY_SYMREF_PREFIX)) {
							string[] parts = capability.Substring(CAPABILITY_SYMREF_PREFIX.Length).SplitRegex(":", 2);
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
					SetProtocolVersion(TransferConfig.ProtocolVersion.V0);
				}
				else if (!isV1 && GitProtocolConstants.VERSION_2.Equals(line)) {
					// Protocol V2: remaining lines are capabilities as
					// key=value pairs
					SetProtocolVersion(TransferConfig.ProtocolVersion.V2);
					ReadCapabilitiesV2();
					// Break out here so that stateless RPC transports get a
					// chance to set up the output stream.
					return false;
				}
				else {
					SetProtocolVersion(TransferConfig.ProtocolVersion.V0);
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

	/*
	 * Issue a protocol V2 ls-refs command and read its response.
	 *
	 * @param refSpecs
	 *            to produce ref prefixes from if the server supports git
	 *            protocol V2
	 * @param additionalPatterns
	 *            to use for ref prefixes if the server supports git protocol V2
	 * @throws TransportException
	 *             if the command could not be run or its output not be read
	 */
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
		pckOut.WriteString("command=" + GitProtocolConstants.COMMAND_LS_REFS);
		//$NON-NLS-1$
		// Add the user-agent
		string agent = UserAgent.Get();
		if (agent != null && IsCapableOf(GitProtocolConstants.OPTION_AGENT)) {
			pckOut.WriteString(GitProtocolConstants.OPTION_AGENT + '=' + agent);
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
		Map<string, Ref> avail = new LinkedHashMap<string, Ref>();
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
			string src = spec.GetSource();
			if (ObjectId.IsId(src)) {
				continue;
			}
			if (spec.IsWildcard()) {
				patterns.Add(src.SubstringTo(0, src.IndexOfOrdinal('*')));
			}
			else {
				patterns.Add(src);
				patterns.Add(Constants.R_REFS + src);
				patterns.Add(Constants.R_HEADS + src);
				patterns.Add(Constants.R_TAGS + src);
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

	private void ProcessLineV1(string name, ObjectId id, Map<string, Ref> avail) {
		if (name.EndsWithOrdinal("^{}")) {
			//$NON-NLS-1$
			name = name.SubstringTo(0, name.Length - 3);
			Ref prior = avail.Get(name);
			if (prior == null) {
				throw new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().advertisementCameBefore, name, name));
			}
			if (prior.GetPeeledObjectId() != null) {
				throw DuplicateAdvertisement(name + "^{}");
				//$NON-NLS-1$
			}
			avail.Put(name, new ObjectIdRef.PeeledTag(Ref.Storage.NETWORK, name, prior.GetObjectId(), id));
		}
		else {
			Ref prior = avail.Put(name, new ObjectIdRef.PeeledNonTag(Ref.Storage.NETWORK, name, id));
			if (prior != null) {
				throw DuplicateAdvertisement(name);
			}
		}
	}

	private void ProcessLineV2(string line, ObjectId id, string rest, Map<string, Ref> avail, Map<string, string> symRefs) {
		string[] parts = rest.SplitRegex(" ");
		//$NON-NLS-1$
		string name = parts[0];
		// Two attributes possible, symref-target or peeled
		string symRefTarget = null;
		string peeled = null;
		for (int i = 1; i < parts.Length; i++) {
			if (parts[i].StartsWithOrdinal(GitProtocolConstants.REF_ATTR_SYMREF_TARGET)) {
				if (symRefTarget != null) {
					throw new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().duplicateRefAttribute, line));
				}
				symRefTarget = parts[i].Substring(GitProtocolConstants.REF_ATTR_SYMREF_TARGET.Length);
			}
			else if (parts[i].StartsWithOrdinal(GitProtocolConstants.REF_ATTR_PEELED)) {
				if (peeled != null) {
					throw new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().duplicateRefAttribute, line));
				}
				peeled = parts[i].Substring(GitProtocolConstants.REF_ATTR_PEELED.Length);
			}
			if (peeled != null && symRefTarget != null) {
				break;
			}
		}
		Ref idRef;
		if (peeled != null) {
			idRef = new ObjectIdRef.PeeledTag(Ref.Storage.NETWORK, name, id, ToId(line, peeled));
		}
		else {
			idRef = new ObjectIdRef.PeeledNonTag(Ref.Storage.NETWORK, name, id);
		}
		Ref prior = avail.Put(name, idRef);
		if (prior != null) {
			throw DuplicateAdvertisement(name);
		}
		if (!StringUtils.IsEmptyOrNull(symRefTarget)) {
			symRefs.Put(name, symRefTarget);
		}
	}

	/*
	 * Updates the given refMap with {@link SymbolicRef}s defined by the given
	 * symRefs.
	 * <p>
	 * For each entry, symRef, in symRefs, whose value is a key in refMap, adds
	 * a new entry to refMap with that same key and value of a new
	 * {@link SymbolicRef} with source=symRef.key and
	 * target=refMap.get(symRef.value), then removes that entry from symRefs.
	 * <p>
	 * If refMap already contains an entry for symRef.key, it is replaced.
	 * </p>
	 * <p>
	 * For example, given:
	 * </p>
	 *
	 * <pre>
	 * refMap.put("refs/heads/main", ref);
	 * symRefs.put("HEAD", "refs/heads/main");
	 * </pre>
	 *
	 * then:
	 *
	 * <pre>
	 * updateWithSymRefs(refMap, symRefs);
	 * </pre>
	 *
	 * has the <em>effect</em> of:
	 *
	 * <pre>
	 * refMap.put("HEAD",
	 * 		new SymbolicRef("HEAD", refMap.get(symRefs.remove("HEAD"))))
	 * </pre>
	 * <p>
	 * Any entry in symRefs whose value is not a key in refMap is ignored. Any
	 * circular symRefs are ignored.
	 * </p>
	 * <p>
	 * Upon completion, symRefs will contain only any unresolvable entries.
	 * </p>
	 *
	 * @param refMap
	 *            a non-null, modifiable, Map to update, and the provider of
	 *            symref targets.
	 * @param symRefs
	 *            a non-null, modifiable, Map of symrefs.
	 * @throws NullPointerException
	 *             if refMap or symRefs is null
	 */
	internal static void UpdateWithSymRefs(Map<string, Ref> refMap, Map<string, string> symRefs) {
		bool haveNewRefMapEntries = !refMap.IsEmpty();
		while (!symRefs.IsEmpty() && haveNewRefMapEntries) {
			haveNewRefMapEntries = false;
			Iterator<Map.Entry<string, string>> iterator = symRefs.EntrySet().Iterator();
			while (iterator.HasNext()) {
				Map.Entry<string, string> symRef = iterator.Next();
				if (!symRefs.ContainsKey(symRef.GetValue())) {
					// defer forward reference
					Ref r = refMap.Get(symRef.GetValue());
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
		string headRefName = symRefs.Get(Constants.HEAD);
		if (headRefName != null && !refMap.ContainsKey(headRefName)) {
			Ref headRef = refMap.Get(Constants.HEAD);
			if (headRef != null) {
				ObjectId headObj = headRef.GetObjectId();
				headRef = new ObjectIdRef.PeeledNonTag(Ref.Storage.NETWORK, headRefName, headObj);
				refMap.Put(headRefName, headRef);
				headRef = new SymbolicRef(Constants.HEAD, headRef);
				refMap.Put(Constants.HEAD, headRef);
				symRefs.Remove(Constants.HEAD);
			}
		}
	}

	/*
	 * Create an exception to indicate problems finding a remote repository. The
	 * caller is expected to throw the returned exception.
	 *
	 * Subclasses may override this method to provide better diagnostics.
	 *
	 * @param cause
	 *            root cause exception
	 * @return a TransportException saying a repository cannot be found and
	 *         possibly why.
	 */
	protected internal virtual TransportException NoRepository(System.Exception cause) {
		return new NoRemoteRepositoryException(uri, JGitText.Get().notFound, cause);
	}

	/*
	 * Whether this option is supported
	 *
	 * @param option
	 *            option string
	 * @return whether this option is supported
	 */
	protected internal virtual bool IsCapableOf(string option) {
		return remoteCapabilities.ContainsKey(option);
	}

	/*
	 * Request capability
	 *
	 * @param b
	 *            buffer
	 * @param option
	 *            option we want
	 * @return {@code true} if the requested option is supported
	 */
	protected internal virtual bool WantCapability(StringBuilder b, string option) {
		if (!IsCapableOf(option)) {
			return false;
		}
		b.Append(' ');
		b.Append(option);
		return true;
	}

	/*
	 * Return a capability value.
	 *
	 * @param option
	 *            to get
	 * @return the value stored, if any.
	 */
	protected internal virtual string GetCapability(string option) {
		return remoteCapabilities.Get(option);
	}

	/*
	 * Add user agent capability
	 *
	 * @param b
	 *            a {@link java.lang.StringBuilder} object.
	 */
	protected internal virtual void AddUserAgentCapability(StringBuilder b) {
		string a = UserAgent.Get();
		if (a != null && remoteCapabilities.Get(GitProtocolConstants.OPTION_AGENT) != null) {
			b.Append(' ').Append(GitProtocolConstants.OPTION_AGENT).Append('=').Append(a);
		}
	}

	public override string GetPeerUserAgent() {
		string agent = remoteCapabilities.Get(GitProtocolConstants.OPTION_AGENT);
		return agent != null ? agent : base.GetPeerUserAgent();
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

	/*
	 * Tell the peer we are disconnecting, if it cares to know.
	 */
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
