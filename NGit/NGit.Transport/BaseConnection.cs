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
using JGitText = NGit.Internal.JGitText;
using Ref = NGit.Ref;
using TransportException = NGit.Errors.TransportException;

/*
 * Base helper class for implementing operations connections.
 *
 * @see BasePackConnection
 * @see BaseFetchConnection
 */
public abstract class BaseConnection : Connection {
	private Map<string, Ref> advertisedRefs = Collections.EmptyMap<string, Ref>();

	private string peerUserAgent;

	private bool startedOperation;

	private Writer messageWriter;

	public virtual Map<string, Ref> GetRefsMap() {
		return advertisedRefs;
	}

	public Collection<Ref> GetRefs() {
		return advertisedRefs.Values();
	}

	public Ref GetRef(string name) {
		return advertisedRefs.Get(name);
	}

	public virtual string GetMessages() {
		return messageWriter != null ? messageWriter.ToString() : "";
		//$NON-NLS-1$
	}

	/*
	 * {@inheritDoc}
	 *
	 * User agent advertised by the remote server.
	 * @since 4.0
	 */
	public virtual string GetPeerUserAgent() {
		return peerUserAgent;
	}

	/*
	 * Remember the remote peer's agent.
	 *
	 * @param agent
	 *            remote peer agent string.
	 * @since 4.0
	 */
	protected internal virtual void SetPeerUserAgent(string agent) {
		peerUserAgent = agent;
	}

	public abstract void Close();

	/*
	 * Denote the list of refs available on the remote repository.
	 * <p>
	 * Implementors should invoke this method once they have obtained the refs
	 * that are available from the remote repository.
	 *
	 * @param all
	 *            the complete list of refs the remote has to offer. This map
	 *            will be wrapped in an unmodifiable way to protect it, but it
	 *            does not get copied.
	 */
	protected internal virtual void Available(Map<string, Ref> all) {
		advertisedRefs = Collections.UnmodifiableMap<string, Ref>(all);
	}

	/*
	 * Helper method for ensuring one-operation per connection. Check whether
	 * operation was already marked as started, and mark it as started.
	 *
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             if operation was already marked as started.
	 */
	protected internal virtual void MarkStartedOperation() {
		if (startedOperation) {
			throw new TransportException(JGitText.Get().onlyOneOperationCallPerConnectionIsSupported);
		}
		startedOperation = true;
	}

	/*
	 * Get the writer that buffers messages from the remote side.
	 *
	 * @return writer to store messages from the remote.
	 */
	protected internal virtual Writer GetMessageWriter() {
		if (messageWriter == null) {
			SetMessageWriter(new StringWriter());
		}
		return messageWriter;
	}

	/*
	 * Set the writer that buffers messages from the remote side.
	 *
	 * @param writer
	 *            the writer that messages will be delivered to. The writer's
	 *            {@code toString()} method should be overridden to return the
	 *            complete contents.
	 */
	protected internal virtual void SetMessageWriter(Writer writer) {
		if (messageWriter != null) {
			throw new System.InvalidOperationException(JGitText.Get().writerAlreadyInitialized);
		}
		messageWriter = writer;
	}
}
