/*
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2009, JetBrains s.r.o.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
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

/// <summary>Marker interface an object transport using Git pack transfers.</summary>
/// <seealso cref="BasePackFetchConnection"/>
/// <seealso cref="BasePackPushConnection"/>
/// <remarks>
/// Implementations of PackTransport setup connections and move objects back and
/// forth by creating pack files on the source side and indexing them on the
/// receiving side.
/// </remarks>
[Sharpen.JavaName("PackTransport")]
public interface IPackTransport {
}
