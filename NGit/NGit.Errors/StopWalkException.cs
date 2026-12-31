/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using RevFilter = NGit.Revwalk.Filter.RevFilter;

/// <summary>Stops the driver loop of walker and finish with current results.</summary>
/// <seealso cref="RevFilter"/>
public class StopWalkException : Sharpen.RuntimeException {
	/// <summary>Singleton instance for throwing within a filter.</summary>
	[Sharpen.JavaName("INSTANCE")] public static readonly StopWalkException Instance = new StopWalkException();

	private StopWalkException() {
		// Nothing.
	}
}
