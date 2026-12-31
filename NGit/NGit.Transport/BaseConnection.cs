/*
 * Copyright (C) 2010, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using TransportException = NGit.Errors.TransportException;

/// <summary>Base helper class for implementing operations connections.</summary>
/// <seealso cref="BasePackConnection"/>
/// <seealso cref="BaseFetchConnection"/>
public abstract class BaseConnection : IConnection {
	private Map<string, IRef> advertisedRefs = Collections.EmptyMap<string, IRef>();

	private string peerUserAgent;

	private bool startedOperation;

	private Writer messageWriter;

	public virtual Map<string, IRef> RefsMap => advertisedRefs;

	public Collection<IRef> Refs => advertisedRefs.Values();

	public IRef GetRef(string name) {
		return advertisedRefs.Get(name);
	}

	public virtual string GetMessages() {
		return messageWriter != null ? messageWriter.ToString() : "";
		//$NON-NLS-1$
	}

	/// <summary>User agent advertised by the remote server.</summary>
	public virtual string PeerUserAgent => peerUserAgent;

	/// <summary>Remember the remote peer's agent.</summary>
	/// <param name="agent">remote peer agent string.</param>
	protected internal virtual void SetPeerUserAgent(string agent) {
		peerUserAgent = agent;
	}

	public abstract void Close();

	/// <summary>Denote the list of refs available on the remote repository.</summary>
	/// <param name="all">
	/// the complete list of refs the remote has to offer. This map
	///            will be wrapped in an unmodifiable way to protect it, but it
	///            does not get copied.
	/// </param>
	/// <remarks>
	/// Implementors should invoke this method once they have obtained the refs
	/// that are available from the remote repository.
	/// </remarks>
	protected internal virtual void Available(Map<string, IRef> all) {
		advertisedRefs = Collections.UnmodifiableMap<string, IRef>(all);
	}

	/// <summary>
	/// Helper method for ensuring one-operation per connection. Check whether
	/// operation was already marked as started, and mark it as started.
	/// </summary>
	/// <exception cref="TransportException">if operation was already marked as started.</exception>
	protected internal virtual void MarkStartedOperation() {
		if (startedOperation) {
			throw new TransportException(JGitText.Get().onlyOneOperationCallPerConnectionIsSupported);
		}
		startedOperation = true;
	}

	/// <summary>Get the writer that buffers messages from the remote side.</summary>
	/// <value>writer to store messages from the remote.</value>
	protected internal virtual Writer MessageWriter {
		get {
			if (messageWriter == null) {
				MessageWriter = new StringWriter();
			}
			return messageWriter;
		}
		set {
			if (messageWriter != null) {
				throw new System.InvalidOperationException(JGitText.Get().writerAlreadyInitialized);
			}
			messageWriter = value;
		}
	}
}
