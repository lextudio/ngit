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

/// <summary>Describes a change to one or more keys in the configuration.</summary>
public class ConfigChangedEvent : RepositoryEvent<IConfigChangedListener> {
	public override System.Type ListenerType => typeof(IConfigChangedListener);

	public override void Dispatch(IConfigChangedListener listener) {
		listener.OnConfigChanged(this);
	}
}
