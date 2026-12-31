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

/// <summary>Receives <see cref="IndexChangedEvent"/>s.</summary>
[Sharpen.JavaName("IndexChangedListener")]
public interface IIndexChangedListener : IRepositoryListener {
	/// <summary>Invoked when any change is made to the index.</summary>
	/// <param name="event">information about the changes.</param>
	void OnIndexChanged(IndexChangedEvent @event);

	/// <summary>A listener that calls what it is given.</summary>
	public sealed class Handlers : IIndexChangedListener {
		public System.Action<IndexChangedEvent> WhenIndexChanged { get; set; }
		public void OnIndexChanged(IndexChangedEvent a0) => WhenIndexChanged?.Invoke(a0);
	}
}

public sealed class IndexChangedListenerLambda(System.Action<IndexChangedEvent> body) : IIndexChangedListener {
	public void OnIndexChanged(IndexChangedEvent a0) {
		body(a0);
	}
}
