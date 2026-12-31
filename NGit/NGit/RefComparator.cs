/*
 * Copyright (C) 2008, Charles O'Farrell <charleso@charleso.org>
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>Util for sorting (or comparing) Ref instances by name.</summary>
/// <remarks>Useful for command line tools or writing out refs to file.</remarks>
public class RefComparator : Comparator<IRef> {
	/// <summary>Singleton instance of RefComparator</summary>
	[Sharpen.JavaName("INSTANCE")] public static readonly RefComparator Instance = new RefComparator();

	public virtual int Compare(IRef o1, IRef o2) {
		return CompareTo(o1, o2);
	}

	/// <summary>Sorts the collection of refs, returning a new collection.</summary>
	/// <param name="refs">collection to be sorted</param>
	/// <returns>sorted collection of refs</returns>
	public static Collection<IRef> Sort(Collection<IRef> refs) {
		List<IRef> r = new ArrayList<IRef>(refs);
		Collections.Sort<IRef>(r, Instance);
		return r;
	}

	/// <summary>Compare a reference to a name.</summary>
	/// <param name="o1">the reference instance.</param>
	/// <param name="o2">the name to compare to.</param>
	/// <returns>standard Comparator result of &lt; 0, 0, &gt; 0.</returns>
	public static int CompareTo(IRef o1, string o2) {
		return o1.Name.CompareToOrdinal(o2);
	}

	/// <summary>Compare two references by name.</summary>
	/// <param name="o1">the reference instance.</param>
	/// <param name="o2">the other reference instance.</param>
	/// <returns>standard Comparator result of &lt; 0, 0, &gt; 0.</returns>
	public static int CompareTo(IRef o1, IRef o2) {
		return o1.Name.CompareToOrdinal(o2.Name);
	}
}
