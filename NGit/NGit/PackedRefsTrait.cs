/*
 * Copyright (C) 2026, Nvidia
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>Headers defined on the packed-refs file.</summary>
public class PackedRefsTrait : Sharpen.Enum {
	/// <summary>If in the header, denotes the file has sorted data.</summary>
	[Sharpen.JavaName("SORTED")] public static readonly PackedRefsTrait Sorted = (PackedRefsTrait)new PackedRefsTrait(" sorted").Init("SORTED", 0);

	//$NON-NLS-1$
	/// <summary>If in the header, denotes the file has peeled data for (refs/tags/...).</summary>
	[Sharpen.JavaName("PEELED")] public static readonly PackedRefsTrait Peeled = (PackedRefsTrait)new PackedRefsTrait(" peeled").Init("PEELED", 1);

	//$NON-NLS-1$
	/// <summary>
	/// If in the header, denotes the file has peeled data for all the refs which
	/// are peelable.
	/// </summary>
	[Sharpen.JavaName("FULLY_PEELED")] public static readonly PackedRefsTrait FullyPeeled = (PackedRefsTrait)new PackedRefsTrait(" fully-peeled").Init("FULLY_PEELED", 2);

	private static readonly PackedRefsTrait[] values_ = { Sorted, Peeled, FullyPeeled };

	public static PackedRefsTrait[] Values() {
		return (PackedRefsTrait[])values_.Clone();
	}

	public static PackedRefsTrait ValueOf(string name) {
		return (PackedRefsTrait)Sharpen.Enum.ValueOf(typeof(PackedRefsTrait), name);
	}

	//$NON-NLS-1$
	private readonly string value;

	internal PackedRefsTrait(string value) {
		this.value = value;
	}

	/// <summary>
	/// Gives the string representation of trait like it appears in packed-refs
	/// header
	/// </summary>
	/// <returns>String representation of the trait.</returns>
	public virtual string Value() {
		return value;
	}
}
