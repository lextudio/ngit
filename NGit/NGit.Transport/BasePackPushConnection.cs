/*
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using NoRemoteRepositoryException = NGit.Errors.NoRemoteRepositoryException;
using NotSupportedException = NGit.Errors.NotSupportedException;
using ObjectId = NGit.ObjectId;
using PackProtocolException = NGit.Errors.PackProtocolException;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using TooLargeObjectInPackException = NGit.Errors.TooLargeObjectInPackException;
using TooLargePackException = NGit.Errors.TooLargePackException;
using TransportException = NGit.Errors.TransportException;

/// <summary>Push implementation using the native Git pack transfer service.</summary>
/// <remarks>
/// <para>
/// This is the canonical implementation for transferring objects to the remote
/// repository from the local repository by talking to the 'git-receive-pack'
/// service. Objects are packed on the local side into a pack file and then sent
/// to the remote repository.
/// </para><para>
/// This connection requires only a bi-directional pipe or socket, and thus is
/// easily wrapped up into a local process pipe, anonymous TCP socket, or a
/// command executed through an SSH tunnel.
/// </para><para>
/// This implementation honors
/// <see cref="Transport.IsPushThin"/> option.
/// </para><para>
/// Concrete implementations should just call
/// <see cref="BasePackConnection.Init"/> and
/// <see cref="BasePackConnection.ReadAdvertisedRefs"/> methods in constructor or before any use. They
/// should also handle resources releasing in <c>close()</c> method if needed.</para>
/// </remarks>
public abstract class BasePackPushConnection : BasePackConnection, IPushConnection {
	/// <summary>The client expects a status report after the server processes the pack.</summary>
	[Sharpen.JavaName("CAPABILITY_REPORT_STATUS")] public const string CapabilityReportStatus = "report-status";

	/// <summary>The server supports deleting refs.</summary>
	[Sharpen.JavaName("CAPABILITY_DELETE_REFS")] public const string CapabilityDeleteRefs = "delete-refs";

	/// <summary>The server supports packs with OFS deltas.</summary>
	[Sharpen.JavaName("CAPABILITY_OFS_DELTA")] public const string CapabilityOfsDelta = "ofs-delta";

	/// <summary>The client supports using the 64K side-band for progress messages.</summary>
	[Sharpen.JavaName("CAPABILITY_SIDE_BAND_64K")] public const string CapabilitySideBand64k = "side-band-64k";

	/// <summary>The server supports the receiving of push options.</summary>
	[Sharpen.JavaName("CAPABILITY_PUSH_OPTIONS")] public const string CapabilityPushOptions = "push-options";

	private readonly bool thinPack;

	private readonly bool atomic;

	private readonly bool useBitmaps;

	/// <summary>A list of option strings associated with this push.</summary>
	private List<string> pushOptions;

	private bool capableAtomic;

	private bool capableDeleteRefs;

	private bool capableReport;

	private bool capableSideBand;

	private bool capableOfsDelta;

	private bool capablePushOptions;

	private bool sentCommand;

	private bool writePack;

	/// <summary>Time in milliseconds spent transferring the pack data.</summary>
	private long packTransferTime;

	/// <summary>Create a new connection to push using the native git transport.</summary>
	/// <param name="packTransport">the transport.</param>
	public BasePackPushConnection(IPackTransport packTransport) : base(packTransport) {
		thinPack = transport.IsPushThin;
		atomic = transport.IsPushAtomic;
		pushOptions = transport.PushOptions;
		useBitmaps = transport.IsPushUseBitmaps;
	}

	public virtual void Push(IProgressMonitor monitor, Map<string, RemoteRefUpdate> refUpdates) {
		Push(monitor, refUpdates, null);
	}

	public virtual void Push(IProgressMonitor monitor, Map<string, RemoteRefUpdate> refUpdates, OutputStream outputStream) {
		MarkStartedOperation();
		DoPush(monitor, refUpdates, outputStream);
	}

	protected internal override TransportException NoRepository(System.Exception cause) {
		// Sadly we cannot tell the "invalid URI" case from "push not allowed".
		// Opening a fetch connection can help us tell the difference, as any
		// useful repository is going to support fetch if it also would allow
		// push. So if fetch throws NoRemoteRepositoryException we know the
		// URI is wrong. Otherwise we can correctly state push isn't allowed
		// as the fetch connection opened successfully.
		//
		TransportException te;
		try {
			transport.OpenFetch().Close();
			te = new TransportException(uri, JGitText.Get().pushNotPermitted);
		}
		catch (NoRemoteRepositoryException e) {
			// Fetch concluded the repository doesn't exist.
			te = e;
		}
		catch (NotSupportedException e) {
			te = new TransportException(uri, JGitText.Get().pushNotPermitted, e);
		}
		catch (TransportException e) {
			te = new TransportException(uri, JGitText.Get().pushNotPermitted, e);
		}
		te.AddSuppressed(cause);
		return te;
	}

	/// <summary>Push one or more objects and update the remote repository.</summary>
	/// <param name="monitor">progress monitor to receive status updates.</param>
	/// <param name="refUpdates">update commands to be applied to the remote repository.</param>
	/// <param name="outputStream">output stream to write sideband messages to</param>
	/// <exception cref="TransportException">if any exception occurs.</exception>
	protected internal virtual void DoPush(IProgressMonitor monitor, Map<string, RemoteRefUpdate> refUpdates, OutputStream outputStream) {
		System.Exception suppressedThrowable = null;
		try {
			WriteCommands(refUpdates.Values(), monitor, outputStream);
			if (pushOptions != null && capablePushOptions) {
				TransmitOptions();
			}
			if (writePack) {
				WritePack(refUpdates, monitor);
			}
		}
		catch (TransportException e) {
			suppressedThrowable = e;
			throw e;
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			TransportException transportException = new TransportException(uri, e.Message, e);
			suppressedThrowable = transportException;
			throw transportException;
		}
		finally {
			try {
				if (sentCommand) {
					if (capableReport) {
						ReadStatusReport(refUpdates);
					}
					if (capableSideBand) {
						// Ensure the data channel is at EOF, so we know we have
						// read all side-band data from all channels and have a
						// complete copy of the messages (if any) buffered from
						// the other data channels.
						//
						int b = @in.Read();
						if (0 <= b) {
							throw new TransportException(uri, MessageFormat.Format(JGitText.Get().expectedEOFReceived, Character.ValueOf((char)b)));
						}
					}
				}
			}
			catch (TransportException e) {
				if (suppressedThrowable != null) {
					e.AddSuppressed(suppressedThrowable);
				}
				throw e;
			}
			catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
				TransportException transportException = new TransportException(uri, e.Message, e);
				if (suppressedThrowable != null) {
					transportException.AddSuppressed(suppressedThrowable);
				}
				throw transportException;
			}
			if (@in is SideBandInputStream) {
				((SideBandInputStream)@in).DrainMessages();
			}
			Close();
		}
	}

	private void WriteCommands(Collection<RemoteRefUpdate> refUpdates, IProgressMonitor monitor, OutputStream outputStream) {
		string capabilities = EnableCapabilities(monitor, outputStream);
		if (atomic && !capableAtomic) {
			throw new TransportException(uri, JGitText.Get().atomicPushNotSupported);
		}
		if (pushOptions != null && !capablePushOptions) {
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().pushOptionsNotSupported, pushOptions.ToString()));
		}
		foreach (RemoteRefUpdate rru in refUpdates) {
			if (!capableDeleteRefs && rru.IsDelete) {
				rru.SetStatus(RemoteRefUpdate.Status.RejectedNodelete);
				continue;
			}
			StringBuilder sb = new StringBuilder();
			ObjectId oldId = rru.ExpectedOldObjectId;
			if (oldId == null) {
				IRef advertised = GetRef(rru.RemoteName);
				oldId = advertised != null ? advertised.ObjectId : null;
				if (oldId == null) {
					oldId = ObjectId.ZeroId();
				}
			}
			sb.Append(oldId.Name());
			sb.Append(' ');
			sb.Append(rru.NewObjectId.Name());
			sb.Append(' ');
			sb.Append(rru.RemoteName);
			if (!sentCommand) {
				sentCommand = true;
				sb.Append(capabilities);
			}
			pckOut.WriteString(sb.ToString());
			rru.SetStatus(RemoteRefUpdate.Status.AwaitingReport);
			if (!rru.IsDelete) {
				writePack = true;
			}
		}
		if (monitor.IsCancelled) {
			throw new TransportException(uri, JGitText.Get().pushCancelled);
		}
		pckOut.End();
		outNeedsEnd = false;
	}

	private void TransmitOptions() {
		foreach (string pushOption in pushOptions) {
			pckOut.WriteString(pushOption);
		}
		pckOut.End();
	}

	private string EnableCapabilities(IProgressMonitor monitor, OutputStream outputStream) {
		StringBuilder line = new StringBuilder();
		if (atomic) {
			capableAtomic = WantCapability(line, GitProtocolConstants.CapabilityAtomic);
		}
		capableReport = WantCapability(line, CapabilityReportStatus);
		capableDeleteRefs = WantCapability(line, CapabilityDeleteRefs);
		capableOfsDelta = WantCapability(line, CapabilityOfsDelta);
		if (pushOptions != null) {
			capablePushOptions = WantCapability(line, CapabilityPushOptions);
		}
		capableSideBand = WantCapability(line, CapabilitySideBand64k);
		if (capableSideBand) {
			@in = new SideBandInputStream(@in, monitor, MessageWriter, outputStream);
			pckIn = new PacketLineIn(@in);
		}
		AddUserAgentCapability(line);
		if (line.Length() > 0) {
			line.SetCharAt(0, '\u0000');
		}
		return line.ToString();
	}

	private void WritePack(Map<string, RemoteRefUpdate> refUpdates, IProgressMonitor monitor) {
		Set<ObjectId> remoteObjects = new HashSet<ObjectId>();
		Set<ObjectId> newObjects = new HashSet<ObjectId>();
		using (PackWriter writer = new PackWriter(transport.PackConfig, local.NewObjectReader()))
		{
			foreach (IRef r in Refs) {
				// only add objects that we actually have
				ObjectId oid = r.ObjectId;
				if (local.ObjectDatabase.Has(oid)) {
					remoteObjects.Add(oid);
				}
			}
			remoteObjects.AddAll(additionalHaves);
			foreach (RemoteRefUpdate r in refUpdates.Values()) {
				if (!ObjectId.ZeroId().Equals(r.NewObjectId)) {
					newObjects.Add(r.NewObjectId);
				}
			}
			writer.SetIndexDisabled(true);
			writer.UseCachedPacks = true;
			writer.UseBitmaps = useBitmaps;
			writer.IsThin = thinPack;
			writer.IsReuseValidatingObjects = false;
			writer.IsDeltaBaseAsOffset = capableOfsDelta;
			writer.PreparePack(monitor, newObjects, remoteObjects);
			writer.WritePack(monitor, monitor, @out);
			packTransferTime = writer.Statistics.TimeWriting;
		}
	}

	private void ReadStatusReport(Map<string, RemoteRefUpdate> refUpdates) {
		string unpackLine = ReadStringLongTimeout();
		if (!unpackLine.StartsWithOrdinal("unpack ")) {
			throw new PackProtocolException(uri, MessageFormat.Format(JGitText.Get().unexpectedReportLine, unpackLine));
		}
		string unpackStatus = unpackLine.Substring("unpack ".Length);
		//$NON-NLS-1$
		if (unpackStatus.StartsWithOrdinal("error Pack exceeds the limit of")) {
			//$NON-NLS-1$
			throw new TooLargePackException(uri, unpackStatus.Substring("error ".Length));
			//$NON-NLS-1$
		}
		else if (unpackStatus.StartsWithOrdinal("error Object too large")) {
			//$NON-NLS-1$
			throw new TooLargeObjectInPackException(uri, unpackStatus.Substring("error ".Length));
			//$NON-NLS-1$
		}
		else if (!unpackStatus.Equals("ok")) {
			//$NON-NLS-1$
			throw new TransportException(uri, MessageFormat.Format(JGitText.Get().errorOccurredDuringUnpackingOnTheRemoteEnd, unpackStatus));
		}
		foreach (string refLine in pckIn.ReadStrings()) {
			bool ok = false;
			int refNameEnd = -1;
			if (refLine.StartsWithOrdinal("ok ")) {
				//$NON-NLS-1$
				ok = true;
				refNameEnd = refLine.Length;
			}
			else if (refLine.StartsWithOrdinal("ng ")) {
				//$NON-NLS-1$
				ok = false;
				refNameEnd = refLine.IndexOfOrdinal(' ', 3);
			}
			if (refNameEnd == -1) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unexpectedReportLine2, uri, refLine));
			}
			string refName = refLine.SubstringTo(3, refNameEnd);
			string message = (ok ? null : refLine.Substring(refNameEnd + 1));
			RemoteRefUpdate rru = refUpdates.Get(refName);
			if (rru == null) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().unexpectedRefReport, uri, refName));
			}
			if (ok) {
				rru.SetStatus(RemoteRefUpdate.Status.Ok);
			}
			else {
				rru.SetStatus(RemoteRefUpdate.Status.RejectedOtherReason);
				rru.SetMessage(message);
			}
		}
		foreach (RemoteRefUpdate rru in refUpdates.Values()) {
			if (rru.GetStatus() == RemoteRefUpdate.Status.AwaitingReport) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedReportForRefNotReceived, uri, rru.RemoteName));
			}
		}
	}

	private string ReadStringLongTimeout() {
		if (timeoutIn == null) {
			return pckIn.ReadString();
		}
		// The remote side may need a lot of time to choke down the pack
		// we just sent them. There may be many deltas that need to be
		// resolved by the remote. Its hard to say how long the other
		// end is going to be silent. Taking 10x the configured timeout
		// or the time spent transferring the pack, whichever is larger,
		// gives the other side some reasonable window to process the data,
		// but this is just a wild guess.
		//
		int oldTimeout = timeoutIn.Timeout;
		int sendTime = (int)JavaMath.Min(packTransferTime, 28800000L);
		try {
			int timeout = 10 * JavaMath.Max(sendTime, oldTimeout);
			timeoutIn.Timeout = (timeout < 0) ? Integer.MAX_VALUE : timeout;
			return pckIn.ReadString();
		}
		finally {
			timeoutIn.Timeout = oldTimeout;
		}
	}

	/// <summary>Gets the list of option strings associated with this push.</summary>
	/// <value>pushOptions</value>
	public virtual List<string> PushOptions => pushOptions;

	/// <summary>Whether to use bitmaps for push.</summary>
	/// <value>true if push use bitmaps.</value>
	public virtual bool IsUseBitmaps => useBitmaps;
}
