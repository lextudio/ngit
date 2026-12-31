/*
 * Copyright (C) 2019, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk;

using Sharpen;

/// <summary>
/// Specialized comparator for <c>Instant</c>s. If either timestamp has a zero
/// fraction, compares only seconds. If either timestamp has no time fraction
/// smaller than a millisecond, compares only milliseconds. If either timestamp
/// has no fraction smaller than a microsecond, compares only microseconds.
/// </summary>
internal class InstantComparator : Comparator<Instant> {
	public virtual int Compare(Instant a, Instant b) {
		return Compare(a, b, false);
	}

	/// <summary>
	/// Compares two <c>Instant</c>s to the lower resolution of the two
	/// instants. See <see cref="InstantComparator"/>.
	/// </summary>
	/// <param name="a">first <c>Instant</c> to compare</param>
	/// <param name="b">second <c>Instant</c> to compare</param>
	/// <param name="forceSecondsOnly">whether to omit all fraction comparison</param>
	/// <returns>
	/// a value &lt; 0 if a &lt; b, a value &gt; 0 if a &gt; b, and 0 if
	///         a == b
	/// </returns>
	public virtual int Compare(Instant a, Instant b, bool forceSecondsOnly) {
		long aSeconds = a.GetEpochSecond();
		long bSeconds = b.GetEpochSecond();
		int result = Long.Compare(aSeconds, bSeconds);
		if (result != 0) {
			return result;
		}
		int aSubSecond = a.GetNano();
		int bSubSecond = b.GetNano();
		if (forceSecondsOnly || (aSubSecond == 0) || (bSubSecond == 0)) {
			// Don't check the subseconds part.
			return 0;
		}
		else if (aSubSecond != bSubSecond) {
			// If either has nothing smaller than a millisecond, compare only
			// milliseconds.
			int aSubMillis = aSubSecond % 1_000_000;
			int bSubMillis = bSubSecond % 1_000_000;
			if (aSubMillis == 0) {
				bSubSecond -= bSubMillis;
			}
			else if (bSubMillis == 0) {
				aSubSecond -= aSubMillis;
			}
			else {
				// Same again, but for microsecond resolution. NTFS has 100ns
				// resolution, but WindowsFileAttributes may provide only
				// microseconds (1000ns). Similar for some Unix file systems.
				int aSubMicros = aSubSecond % 1000;
				int bSubMicros = bSubSecond % 1000;
				if (aSubMicros == 0) {
					bSubSecond -= bSubMicros;
				}
				else if (bSubMicros == 0) {
					aSubSecond -= aSubMicros;
				}
			}
		}
		return Integer.Compare(aSubSecond, bSubSecond);
	}
}
