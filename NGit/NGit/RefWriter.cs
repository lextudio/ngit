/*
 * Copyright (C) 2008, Charles O'Farrell <charleso@charleso.org>
 * Copyright (C) 2009-2010, Google Inc.
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using RefMap = NGit.Util.RefMap;

/// <summary>
/// Writes out refs to the <see cref="Constants.InfoRefs"/> and
/// <see cref="Constants.PackedRefs"/> files.
///
/// This class is abstract as the writing of the files must be handled by the
/// caller. This is because it is used by transport classes as well.
/// </summary>
/// <remarks>
/// Deprecated. since 7.7
///
/// Contains a bug in trait handling; retained for backward compatibility
/// and will be removed in the next version. Use <see cref="PackedRefsWriter"/>
/// instead.
/// </remarks>
public abstract class RefWriter : PackedRefsWriter {
	/// <summary>Constructor for RefWriter.</summary>
	/// <param name="refs">
	/// the complete set of references. This should have been computed
	///            by applying updates to the advertised refs already discovered.
	/// </param>
	public RefWriter(Collection<IRef> refs) : base(RefComparator.Sort(refs), EnumSet.Of<PackedRefsTrait>(PackedRefsTrait.Sorted)) {
		if (ContainsAnyPeeledRef(this.refs)) {
			this.traits.Add(PackedRefsTrait.Peeled);
		}
	}

	/// <summary>Constructor for RefWriter.</summary>
	/// <param name="refs">
	/// the complete set of references. This should have been computed
	///            by applying updates to the advertised refs already discovered.
	/// </param>
	public RefWriter(Map<string, IRef> refs) : base(refs is RefMap ? refs.Values() : RefComparator.Sort(refs.Values()), EnumSet.Of<PackedRefsTrait>(PackedRefsTrait.Sorted)) {
		if (ContainsAnyPeeledRef(this.refs)) {
			this.traits.Add(PackedRefsTrait.Peeled);
		}
	}

	/// <summary>Constructor for RefWriter.</summary>
	/// <param name="refs">
	/// the complete set of references. This should have been computed
	///            by applying updates to the advertised refs already discovered.
	/// </param>
	public RefWriter(global::NGit.Util.RefList<IRef> refs) : base(refs.AsList(), EnumSet.Of<PackedRefsTrait>(PackedRefsTrait.Sorted)) {
		if (ContainsAnyPeeledRef(this.refs)) {
			this.traits.Add(PackedRefsTrait.Peeled);
		}
	}

	private bool ContainsAnyPeeledRef(Collection<IRef> refs) {
		foreach (IRef r in refs) {
			if (r.GetStorage().IsPacked && r.IsPeeled) {
				return true;
			}
		}
		return false;
	}
}
