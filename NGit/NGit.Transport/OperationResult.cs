/*
 * Copyright (C) 2010, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2007-2009, Robin Rosenberg <robin.rosenberg@dewire.com>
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

/// <summary>
/// Class holding result of operation on remote repository. This includes refs
/// advertised by remote repo and local tracking refs updates.
/// </summary>
public abstract class OperationResult {
	internal Map<string, IRef> advertisedRefs = Collections.EmptyMap<string, IRef>();

	internal URIish uri;

	internal readonly SortedMap<string, TrackingRefUpdate> updates = new TreeMap<string, TrackingRefUpdate>();

	internal StringBuilder messageBuffer;

	internal string peerUserAgent;

	/// <summary>Get the URI this result came from.</summary>
	/// <value>the URI describing the location of the remote repository.</value>
	/// <remarks>Each transport instance connects to at most one URI at any point in time.</remarks>
	public virtual URIish URI => uri;

	/// <summary>Get the complete list of refs advertised by the remote.</summary>
	/// <value>
	/// available/advertised refs. Never null. Not modifiable. The
	///         collection can be empty if the remote side has no refs (it is an
	///         empty/newly created repository).
	/// </value>
	/// <remarks>
	/// The returned refs may appear in any order. If the caller needs these to
	/// be sorted, they should be copied into a new array or List and then sorted
	/// by the caller as necessary.
	/// </remarks>
	public virtual Collection<IRef> AdvertisedRefs => Collections.UnmodifiableCollection<IRef>(advertisedRefs.Values());

	/// <summary>Get a single advertised ref by name.</summary>
	/// <param name="name">name of the ref to obtain.</param>
	/// <returns>the requested ref; null if the remote did not advertise this ref.</returns>
	/// <remarks>
	/// The name supplied should be valid ref name. To get a peeled value for a
	/// ref (aka <c>refs/tags/v1.0^{}</c>) use the base name (without
	/// the <c>^{}</c> suffix) and look at the peeled object id.
	/// </remarks>
	public IRef GetAdvertisedRef(string name) {
		return advertisedRefs.Get(name);
	}

	/// <summary>Get the status of all local tracking refs that were updated.</summary>
	/// <value>
	/// unmodifiable collection of local updates. Never null. Empty if
	///         there were no local tracking refs updated.
	/// </value>
	public virtual Collection<TrackingRefUpdate> TrackingRefUpdates => Collections.UnmodifiableCollection<TrackingRefUpdate>(updates.Values());

	/// <summary>Get the status for a specific local tracking ref update.</summary>
	/// <param name="localName">name of the local ref (e.g. "refs/remotes/origin/master").</param>
	/// <returns>
	/// status of the local ref; null if this local ref was not touched
	///         during this operation.
	/// </returns>
	public virtual TrackingRefUpdate GetTrackingRefUpdate(string localName) {
		return updates.Get(localName);
	}

	internal virtual void SetAdvertisedRefs(URIish u, Map<string, IRef> ar) {
		uri = u;
		advertisedRefs = ar;
	}

	internal virtual void Add(TrackingRefUpdate u) {
		updates.Put(u.LocalName, u);
	}

	/// <summary>Get the additional messages, if any, returned by the remote process.</summary>
	/// <value>
	/// the messages returned by the remote, most likely terminated by a
	///         newline (LF) character. The empty string is returned if the
	///         remote produced no additional messages.
	/// </value>
	/// <remarks>
	/// These messages are most likely informational or error messages, sent by
	/// the remote peer, to help the end-user correct any problems that may have
	/// prevented the operation from completing successfully. Application UIs
	/// should try to show these in an appropriate context.
	/// </remarks>
	public virtual string Messages {
		get {
			return messageBuffer != null ? messageBuffer.ToString() : "";
			//$NON-NLS-1$
		}
	}

	internal virtual void AddMessages(string msg) {
		if (msg != null && msg.Length > 0) {
			if (messageBuffer == null) {
				messageBuffer = new StringBuilder();
			}
			messageBuffer.Append(msg);
			if (!msg.EndsWithOrdinal("\n")) {
				messageBuffer.Append('\n');
			}
		}
	}

	/// <summary>Get the user agent advertised by the peer server, if available.</summary>
	/// <value>
	/// advertised user agent, e.g. <c>"JGit/4.0"</c>. Null if the peer
	///         did not advertise version information.
	/// </value>
	public virtual string PeerUserAgent => peerUserAgent;
}
