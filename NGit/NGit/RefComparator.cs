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

/*
 * Util for sorting (or comparing) Ref instances by name.
 * <p>
 * Useful for command line tools or writing out refs to file.
 */
public class RefComparator : Comparator<Ref> {
	/* Singleton instance of RefComparator */
	public static readonly RefComparator INSTANCE = new RefComparator();

	public virtual int Compare(Ref o1, Ref o2) {
		return CompareTo(o1, o2);
	}

	/*
	 * Sorts the collection of refs, returning a new collection.
	 *
	 * @param refs
	 *            collection to be sorted
	 * @return sorted collection of refs
	 */
	public static Collection<Ref> Sort(Collection<Ref> refs) {
		List<Ref> r = new ArrayList<Ref>(refs);
		Collections.Sort<Ref>(r, INSTANCE);
		return r;
	}

	/*
	 * Compare a reference to a name.
	 *
	 * @param o1
	 *            the reference instance.
	 * @param o2
	 *            the name to compare to.
	 * @return standard Comparator result of &lt; 0, 0, &gt; 0.
	 */
	public static int CompareTo(Ref o1, string o2) {
		return o1.GetName().CompareToOrdinal(o2);
	}

	/*
	 * Compare two references by name.
	 *
	 * @param o1
	 *            the reference instance.
	 * @param o2
	 *            the other reference instance.
	 * @return standard Comparator result of &lt; 0, 0, &gt; 0.
	 */
	public static int CompareTo(Ref o1, Ref o2) {
		return o1.GetName().CompareToOrdinal(o2.GetName());
	}
}
