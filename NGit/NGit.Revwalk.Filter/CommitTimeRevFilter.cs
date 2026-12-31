/*
 * Copyright (C) 2009, Mark Struberg <struberg@yahoo.de>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk.Filter;

using Sharpen;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using StopWalkException = NGit.Errors.StopWalkException;

/// <summary>Selects commits based upon the commit time field.</summary>
public abstract class CommitTimeRevFilter : RevFilter {
	/// <summary>Create a new filter to select commits before a given date/time.</summary>
	/// <param name="ts">the point in time to cut on.</param>
	/// <returns>a new filter to select commits on or before <c>ts</c>.</returns>
	/// <remarks>Deprecated. Use <see cref="CommitTimeRevFilter.DoBefore"/> instead.</remarks>
	public static RevFilter DoBefore(Date ts) {
		return DoBefore(ts.ToInstant());
	}

	/// <summary>Create a new filter to select commits before a given date/time.</summary>
	/// <param name="ts">the point in time to cut on.</param>
	/// <returns>a new filter to select commits on or before <c>ts</c>.</returns>
	public static RevFilter DoBefore(Instant ts) {
		return new CommitTimeRevFilter.Before(ts);
	}

	/// <summary>Create a new filter to select commits before a given date/time.</summary>
	/// <param name="ts">the point in time to cut on, in milliseconds</param>
	/// <returns>a new filter to select commits on or before <c>ts</c>.</returns>
	public static RevFilter DoBefore(long ts) {
		return new CommitTimeRevFilter.Before(Instant.OfEpochMilli(ts));
	}

	/// <summary>Create a new filter to select commits after a given date/time.</summary>
	/// <param name="ts">the point in time to cut on.</param>
	/// <returns>a new filter to select commits on or after <c>ts</c>.</returns>
	/// <remarks>Deprecated. Use <see cref="CommitTimeRevFilter.DoAfter"/> instead.</remarks>
	public static RevFilter DoAfter(Date ts) {
		return DoAfter(ts.ToInstant());
	}

	/// <summary>Create a new filter to select commits after a given date/time.</summary>
	/// <param name="ts">the point in time to cut on.</param>
	/// <returns>a new filter to select commits on or after <c>ts</c>.</returns>
	public static RevFilter DoAfter(Instant ts) {
		return new CommitTimeRevFilter.After(ts);
	}

	/// <summary>Create a new filter to select commits after a given date/time.</summary>
	/// <param name="ts">the point in time to cut on, in milliseconds.</param>
	/// <returns>a new filter to select commits on or after <c>ts</c>.</returns>
	public static RevFilter DoAfter(long ts) {
		return DoAfter(Instant.OfEpochMilli(ts));
	}

	/// <summary>
	/// Create a new filter to select commits after or equal a given date/time <c>since</c>
	/// and before or equal a given date/time <c>until</c>.
	/// </summary>
	/// <param name="since">the point in time to cut on.</param>
	/// <param name="until">the point in time to cut off.</param>
	/// <returns>a new filter to select commits between the given date/times.</returns>
	/// <remarks>Deprecated. Use <see cref="CommitTimeRevFilter.DoBetween"/> instead.</remarks>
	public static RevFilter DoBetween(Date since, Date until) {
		return DoBetween(since.ToInstant(), until.ToInstant());
	}

	/// <summary>
	/// Create a new filter to select commits after or equal a given date/time
	/// <c>since</c> and before or equal a given date/time
	/// <c>until</c>.
	/// </summary>
	/// <param name="since">the point in time to cut on.</param>
	/// <param name="until">the point in time to cut off.</param>
	/// <returns>a new filter to select commits between the given date/times.</returns>
	public static RevFilter DoBetween(Instant since, Instant until) {
		return new CommitTimeRevFilter.Between(since, until);
	}

	/// <summary>
	/// Create a new filter to select commits after or equal a given date/time <c>since</c>
	/// and before or equal a given date/time <c>until</c>.
	/// </summary>
	/// <param name="since">the point in time to cut on, in milliseconds.</param>
	/// <param name="until">the point in time to cut off, in millisconds.</param>
	/// <returns>a new filter to select commits between the given date/times.</returns>
	/// <remarks>Deprecated. Use <see cref="CommitTimeRevFilter.DoBetween"/> instead.</remarks>
	public static RevFilter DoBetween(long since, long until) {
		return new CommitTimeRevFilter.Between(Instant.OfEpochMilli(since), Instant.OfEpochMilli(until));
	}

	internal readonly int when;

	internal CommitTimeRevFilter(long ts) {
		when = (int)(ts / 1000);
	}

	internal CommitTimeRevFilter(Instant t) {
		when = (int)t.GetEpochSecond();
	}

	public override RevFilter Clone() {
		return this;
	}

	public override bool RequiresCommitBody() {
		return false;
	}

	internal class Before : CommitTimeRevFilter {
		internal Before(Instant t) : base(t) {
		}

		public override bool Include(RevWalk walker, RevCommit cmit) {
			return cmit.CommitTime <= when;
		}

		public override string ToString() {
			return base.ToString() + "(" + Instant.OfEpochSecond(when) + ")";
		}
	}

	internal class After : CommitTimeRevFilter {
		internal After(Instant t) : base(t) {
		}

		public override bool Include(RevWalk walker, RevCommit cmit) {
			// Since the walker sorts commits by commit time we can be
			// reasonably certain there is nothing remaining worth our
			// scanning if this commit is before the point in question.
			//
			if (cmit.CommitTime < when) {
				throw StopWalkException.Instance;
			}
			return true;
		}

		public override string ToString() {
			return base.ToString() + "(" + Instant.OfEpochSecond(when) + ")";
		}
	}

	internal class Between : CommitTimeRevFilter {
		internal readonly int until;

		internal Between(Instant since, Instant until) : base(since) {
			this.until = (int)until.GetEpochSecond();
		}

		public override bool Include(RevWalk walker, RevCommit cmit) {
			return cmit.CommitTime <= until && cmit.CommitTime >= when;
		}

		public override string ToString() {
			return base.ToString() + "(" + Instant.OfEpochSecond(when) + " - " + Instant.OfEpochSecond(until) + ")";
		}
	}
}
