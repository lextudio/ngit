/*
 * Copyright (C) 2012, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>Base object type accessed during bitmap expansion.</summary>
public abstract class BitmapObject {
	/// <summary>Get Git object type. See <see cref="Constants"/>.</summary>
	/// <value>object type</value>
	public abstract int Type { get; }

	/// <summary>Get the name of this object.</summary>
	/// <value>unique hash of this object.</value>
	public abstract global::NGit.ObjectId ObjectId { get; }
}
