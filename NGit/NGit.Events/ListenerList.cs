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

/// <summary>Manages a thread-safe list of <see cref="IRepositoryListener"/>s.</summary>
public class ListenerList {
	private readonly Map<System.Type, CopyOnWriteArrayList<ListenerHandle>> lists = new ConcurrentHashMap<System.Type, CopyOnWriteArrayList<ListenerHandle>>();

	/// <summary>Register a <see cref="IWorkingTreeModifiedListener"/>.</summary>
	/// <param name="listener">the listener implementation.</param>
	/// <returns>handle to later remove the listener.</returns>
	public virtual ListenerHandle AddWorkingTreeModifiedListener(IWorkingTreeModifiedListener listener) {
		return AddListener<IWorkingTreeModifiedListener>(typeof(IWorkingTreeModifiedListener), listener);
	}

	/// <summary>Register an IndexChangedListener.</summary>
	/// <param name="listener">the listener implementation.</param>
	/// <returns>handle to later remove the listener.</returns>
	public virtual ListenerHandle AddIndexChangedListener(IIndexChangedListener listener) {
		return AddListener<IIndexChangedListener>(typeof(IIndexChangedListener), listener);
	}

	/// <summary>Register a RefsChangedListener.</summary>
	/// <param name="listener">the listener implementation.</param>
	/// <returns>handle to later remove the listener.</returns>
	public virtual ListenerHandle AddRefsChangedListener(IRefsChangedListener listener) {
		return AddListener<IRefsChangedListener>(typeof(IRefsChangedListener), listener);
	}

	/// <summary>Register a ConfigChangedListener.</summary>
	/// <param name="listener">the listener implementation.</param>
	/// <returns>handle to later remove the listener.</returns>
	public virtual ListenerHandle AddConfigChangedListener(IConfigChangedListener listener) {
		return AddListener<IConfigChangedListener>(typeof(IConfigChangedListener), listener);
	}

	/// <summary>Add a listener to the list.</summary>
	/// <typeparam name="T">type of <c>RepositoryListener</c></typeparam>
	/// <param name="type">type of listener being registered.</param>
	/// <param name="listener">the listener instance.</param>
	/// <returns>a handle to later remove the registration, if desired.</returns>
	public virtual ListenerHandle AddListener<T>(System.Type type, T listener) where T : IRepositoryListener {
		ListenerHandle handle = new ListenerHandle(this, type, listener);
		Add(handle);
		return handle;
	}

	/// <summary>Dispatch an event to all interested listeners.</summary>
	/// <param name="event">the event to deliver.</param>
	/// <remarks>Listeners are selected by the type of listener the event delivers to.</remarks>
	public virtual void Dispatch<T>(RepositoryEvent<T> @event) where T : IRepositoryListener {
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

	/// <summary>Raised where <see cref="AddConfigChangedListener"/> would tell a listener.</summary>
	public event System.Action<ConfigChangedEvent> ConfigChanged {
		add => Sharpen.Events.Add(this, "ConfigChanged", value, () => {
			var listener = new IConfigChangedListener.Handlers { WhenConfigChanged = value };
			return AddConfigChangedListener(listener).Remove;
		});
		remove => Sharpen.Events.Remove(this, "ConfigChanged", value);
	}

	/// <summary>Raised where <see cref="AddIndexChangedListener"/> would tell a listener.</summary>
	public event System.Action<IndexChangedEvent> IndexChanged {
		add => Sharpen.Events.Add(this, "IndexChanged", value, () => {
			var listener = new IIndexChangedListener.Handlers { WhenIndexChanged = value };
			return AddIndexChangedListener(listener).Remove;
		});
		remove => Sharpen.Events.Remove(this, "IndexChanged", value);
	}

	/// <summary>Raised where <see cref="AddRefsChangedListener"/> would tell a listener.</summary>
	public event System.Action<RefsChangedEvent> RefsChanged {
		add => Sharpen.Events.Add(this, "RefsChanged", value, () => {
			var listener = new IRefsChangedListener.Handlers { WhenRefsChanged = value };
			return AddRefsChangedListener(listener).Remove;
		});
		remove => Sharpen.Events.Remove(this, "RefsChanged", value);
	}

	/// <summary>Raised where <see cref="AddWorkingTreeModifiedListener"/> would tell a listener.</summary>
	public event System.Action<WorkingTreeModifiedEvent> WorkingTreeModified {
		add => Sharpen.Events.Add(this, "WorkingTreeModified", value, () => {
			var listener = new IWorkingTreeModifiedListener.Handlers { WhenWorkingTreeModified = value };
			return AddWorkingTreeModifiedListener(listener).Remove;
		});
		remove => Sharpen.Events.Remove(this, "WorkingTreeModified", value);
	}
}
