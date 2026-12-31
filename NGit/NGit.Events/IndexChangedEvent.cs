/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Events;

using Sharpen;

/// <summary>Describes a change to one or more paths in the index file.</summary>
public class IndexChangedEvent : RepositoryEvent<IIndexChangedListener> {
	private bool @internal;

	/// <summary>Notify that the index changed</summary>
	/// <param name="internal">
	/// <c>true</c> if the index was changed by the same
	///                     JGit process
	/// </param>
	public IndexChangedEvent(bool @internal) {
		this.@internal = @internal;
	}

	/// <summary>Whether the index was changed by the same JGit process</summary>
	/// <value><c>true</c> if the index was changed by the same JGit process</value>
	public virtual bool IsInternal => @internal;

	public override System.Type ListenerType => typeof(IIndexChangedListener);

	public override void Dispatch(IIndexChangedListener listener) {
		listener.OnIndexChanged(this);
	}
}
