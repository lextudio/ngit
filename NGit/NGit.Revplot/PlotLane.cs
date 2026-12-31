/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revplot;

using Sharpen;

/// <summary>A line space within the graph.</summary>
/// <remarks>Commits are strung onto a lane. For many UIs a lane represents a column.</remarks>
public class PlotLane {
	internal int position;

	/// <summary>Logical location of this lane within the graphing plane.</summary>
	/// <value>location of this lane, 0 through the maximum number of lanes.</value>
	public virtual int Position => position;
}
