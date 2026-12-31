/*
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Events;

using Sharpen;

/// <summary>Receives <see cref="RefsChangedEvent"/>s.</summary>
[Sharpen.JavaName("RefsChangedListener")]
public interface IRefsChangedListener : IRepositoryListener {
	/// <summary>Invoked when any reference changes.</summary>
	/// <param name="event">information about the changes.</param>
	void OnRefsChanged(RefsChangedEvent @event);

	/// <summary>A listener that calls what it is given.</summary>
	public sealed class Handlers : IRefsChangedListener {
		public System.Action<RefsChangedEvent> WhenRefsChanged { get; set; }
		public void OnRefsChanged(RefsChangedEvent a0) => WhenRefsChanged?.Invoke(a0);
	}
}

public sealed class RefsChangedListenerLambda(System.Action<RefsChangedEvent> body) : IRefsChangedListener {
	public void OnRefsChanged(RefsChangedEvent a0) {
		body(a0);
	}
}
