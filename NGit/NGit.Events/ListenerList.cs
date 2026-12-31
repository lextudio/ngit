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

/// <summary>Manages a thread-safe list of <see cref="RepositoryListener"/>s.</summary>
public class ListenerList {
	private readonly Map<System.Type, CopyOnWriteArrayList<ListenerHandle>> lists = new ConcurrentHashMap<System.Type, CopyOnWriteArrayList<ListenerHandle>>();

	/// <summary>Register a <see cref="WorkingTreeModifiedListener"/>.</summary>
	/// <param name="listener">the listener implementation.</param>
	/// <returns>handle to later remove the listener.</returns>
	public virtual ListenerHandle AddWorkingTreeModifiedListener(WorkingTreeModifiedListener listener) {
		return AddListener<WorkingTreeModifiedListener>(typeof(WorkingTreeModifiedListener), listener);
	}

	/// <summary>Register an IndexChangedListener.</summary>
	/// <param name="listener">the listener implementation.</param>
	/// <returns>handle to later remove the listener.</returns>
	public virtual ListenerHandle AddIndexChangedListener(IndexChangedListener listener) {
		return AddListener<IndexChangedListener>(typeof(IndexChangedListener), listener);
	}

	/// <summary>Register a RefsChangedListener.</summary>
	/// <param name="listener">the listener implementation.</param>
	/// <returns>handle to later remove the listener.</returns>
	public virtual ListenerHandle AddRefsChangedListener(RefsChangedListener listener) {
		return AddListener<RefsChangedListener>(typeof(RefsChangedListener), listener);
	}

	/// <summary>Register a ConfigChangedListener.</summary>
	/// <param name="listener">the listener implementation.</param>
	/// <returns>handle to later remove the listener.</returns>
	public virtual ListenerHandle AddConfigChangedListener(ConfigChangedListener listener) {
		return AddListener<ConfigChangedListener>(typeof(ConfigChangedListener), listener);
	}

	/// <summary>Add a listener to the list.</summary>
	/// <typeparam name="T">type of <c>RepositoryListener</c></typeparam>
	/// <param name="type">type of listener being registered.</param>
	/// <param name="listener">the listener instance.</param>
	/// <returns>a handle to later remove the registration, if desired.</returns>
	public virtual ListenerHandle AddListener<T>(System.Type type, T listener) where T : RepositoryListener {
		ListenerHandle handle = new ListenerHandle(this, type, listener);
		Add(handle);
		return handle;
	}

	/// <summary>Dispatch an event to all interested listeners.</summary>
	/// <param name="event">the event to deliver.</param>
	/// <remarks>Listeners are selected by the type of listener the event delivers to.</remarks>
	public virtual void Dispatch<T>(RepositoryEvent<T> @event) where T : RepositoryListener {
		List<ListenerHandle> list = lists.Get(@event.ListenerType);
		if (list != null) {
			foreach (ListenerHandle handle in list) {
				@event.Dispatch((T)(object)handle.listener);
			}
		}
	}

	private void Add(ListenerHandle handle) {
		List<ListenerHandle> list = lists.Get(handle.type);
		if (list == null) {
			CopyOnWriteArrayList<ListenerHandle> newList;
			newList = new CopyOnWriteArrayList<ListenerHandle>();
			list = lists.PutIfAbsent(handle.type, newList);
			if (list == null) {
				list = newList;
			}
		}
		list.Add(handle);
	}

	internal virtual void Remove(ListenerHandle handle) {
		List<ListenerHandle> list = lists.Get(handle.type);
		if (list != null) {
			list.Remove(handle);
		}
	}
}
