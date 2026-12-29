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

/*
 * Manages a thread-safe list of {@link org.eclipse.jgit.events.RepositoryListener}s.
 */
public class ListenerList {
	private readonly Map<System.Type, CopyOnWriteArrayList<ListenerHandle>> lists = new ConcurrentHashMap<System.Type, CopyOnWriteArrayList<ListenerHandle>>();

	/*
	 * Register a {@link org.eclipse.jgit.events.WorkingTreeModifiedListener}.
	 *
	 * @param listener
	 *            the listener implementation.
	 * @return handle to later remove the listener.
	 * @since 4.9
	 */
	public virtual ListenerHandle AddWorkingTreeModifiedListener(WorkingTreeModifiedListener listener) {
		return AddListener<WorkingTreeModifiedListener>(typeof(WorkingTreeModifiedListener), listener);
	}

	/*
	 * Register an IndexChangedListener.
	 *
	 * @param listener
	 *            the listener implementation.
	 * @return handle to later remove the listener.
	 */
	public virtual ListenerHandle AddIndexChangedListener(IndexChangedListener listener) {
		return AddListener<IndexChangedListener>(typeof(IndexChangedListener), listener);
	}

	/*
	 * Register a RefsChangedListener.
	 *
	 * @param listener
	 *            the listener implementation.
	 * @return handle to later remove the listener.
	 */
	public virtual ListenerHandle AddRefsChangedListener(RefsChangedListener listener) {
		return AddListener<RefsChangedListener>(typeof(RefsChangedListener), listener);
	}

	/*
	 * Register a ConfigChangedListener.
	 *
	 * @param listener
	 *            the listener implementation.
	 * @return handle to later remove the listener.
	 */
	public virtual ListenerHandle AddConfigChangedListener(ConfigChangedListener listener) {
		return AddListener<ConfigChangedListener>(typeof(ConfigChangedListener), listener);
	}

	/*
	 * Add a listener to the list.
	 *
	 * @param <T>
	 *            type of {@code RepositoryListener}
	 * @param type
	 *            type of listener being registered.
	 * @param listener
	 *            the listener instance.
	 * @return a handle to later remove the registration, if desired.
	 */
	public virtual ListenerHandle AddListener<T>(System.Type type, T listener) where T : RepositoryListener {
		ListenerHandle handle = new ListenerHandle(this, type, listener);
		Add(handle);
		return handle;
	}

	/*
	 * Dispatch an event to all interested listeners.
	 * <p>
	 * Listeners are selected by the type of listener the event delivers to.
	 *
	 * @param event
	 *            the event to deliver.
	 */
	public virtual void Dispatch<T>(RepositoryEvent<T> @event) where T : RepositoryListener {
		List<ListenerHandle> list = lists.Get(@event.GetListenerType());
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
