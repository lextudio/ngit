/*
 * Copyright (C) 2010, Google Inc.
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

/// <summary>Describes a modification made to a repository.</summary>
/// <typeparam name="T">type of listener this event dispatches to.</typeparam>
public abstract class RepositoryEvent<T> where T : IRepositoryListener {
	internal global::NGit.Repository repository;

	/// <summary>Get the repository that was changed</summary>
	/// <value>the repository that was changed</value>
	public virtual global::NGit.Repository Repository {
		get {
			return repository;
		}
		set {
			if (repository == null) {
				repository = value;
			}
		}
	}

	/// <summary>Get type of listener this event dispatches to</summary>
	/// <value>type of listener this event dispatches to</value>
	public abstract System.Type ListenerType { get; }

	/// <summary>Dispatch this event to the given listener.</summary>
	/// <param name="listener">listener that wants this event.</param>
	public abstract void Dispatch(T listener);

	public override string ToString() {
		string type = this.GetType().GetSimpleName();
		if (repository == null) {
			return type;
		}
		return type + "[" + repository + "]";
	}
}
