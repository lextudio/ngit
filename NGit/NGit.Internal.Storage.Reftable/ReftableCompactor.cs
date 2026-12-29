/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using PersonIdent = NGit.PersonIdent;
using ReflogEntry = NGit.ReflogEntry;

/*
 * Merges reftables and compacts them into a single output.
 * <p>
 * For a partial compaction callers should {@link #setIncludeDeletes(boolean)}
 * to {@code true} to ensure the new reftable continues to use a delete marker
 * to shadow any lower reftable that may have the reference present.
 * <p>
 * By default all log entries within the range defined by
 * {@link #setReflogExpireMinUpdateIndex(long)} and
 * {@link #setReflogExpireMaxUpdateIndex(long)} are copied, even if no
 * references in the output file match the log records. Callers may truncate the
 * log to a more recent time horizon with
 * {@link #setReflogExpireOlderThan(Instant)}, or disable the log
 * altogether with {@code setReflogExpireOldestReflogTime(Instant.MAX)}.
 */
public class ReftableCompactor {
	private readonly ReftableWriter writer;

	private readonly ArrayDeque<ReftableReader> tables = new ArrayDeque<ReftableReader>();

	private bool includeDeletes;

	private long reflogExpireMinUpdateIndex = 0;

	private long reflogExpireMaxUpdateIndex = Long.MAX_VALUE;

	private Instant reflogExpireOldestReflogTime = Instant.EPOCH;

	private ReftableWriter.Stats stats;

	/*
	 * Creates a new compactor.
	 *
	 * @param out
	 *            stream to write the compacted tables to. Caller is responsible
	 *            for closing {@code out}.
	 */
	public ReftableCompactor(OutputStream @out) {
		writer = new ReftableWriter(@out);
	}

	/*
	 * Set configuration for the reftable.
	 *
	 * @param cfg
	 *            configuration for the reftable.
	 * @return {@code this}
	 */
	public virtual ReftableCompactor SetConfig(ReftableConfig cfg) {
		writer.SetConfig(cfg);
		return this;
	}

	/*
	 * Whether to include deletions in the output, which may be necessary for
	 * partial compaction.
	 *
	 * @param deletes
	 *            {@code true} to include deletions in the output, which may be
	 *            necessary for partial compaction.
	 * @return {@code this}
	 */
	public virtual ReftableCompactor SetIncludeDeletes(bool deletes) {
		includeDeletes = deletes;
		return this;
	}

	/*
	 * Set the minimum update index for log entries that appear in the compacted
	 * reftable.
	 *
	 * @param min
	 *            the minimum update index for log entries that appear in the
	 *            compacted reftable. This should be 1 higher than the prior
	 *            reftable's {@code maxUpdateIndex} if this table will be used
	 *            in a stack.
	 * @return {@code this}
	 */
	public virtual ReftableCompactor SetReflogExpireMinUpdateIndex(long min) {
		reflogExpireMinUpdateIndex = min;
		return this;
	}

	/*
	 * Set the maximum update index for log entries that appear in the compacted
	 * reftable.
	 *
	 * @param max
	 *            the maximum update index for log entries that appear in the
	 *            compacted reftable. This should be at least 1 higher than the
	 *            prior reftable's {@code maxUpdateIndex} if this table will be
	 *            used in a stack.
	 * @return {@code this}
	 */
	public virtual ReftableCompactor SetReflogExpireMaxUpdateIndex(long max) {
		reflogExpireMaxUpdateIndex = max;
		return this;
	}

	/*
	 * Set oldest reflog time to preserve.
	 *
	 * @param timeMillis
	 *            oldest log time to preserve. Entries whose timestamps are
	 *            {@code >= timeMillis} will be copied into the output file. Log
	 *            entries that predate {@code timeMillis} will be discarded.
	 *            Specified in Java standard milliseconds since the epoch.
	 * @return {@code this}
	 *
	 * @deprecated Use {@link #setReflogExpireOlderThan(Instant)} instead
	 */
	public virtual ReftableCompactor SetReflogExpireOldestReflogTimeMillis(long timeMillis) {
		return SetReflogExpireOlderThan(timeMillis == Long.MAX_VALUE ? Instant.MAX : Instant.OfEpochMilli(timeMillis));
	}

	/*
	 * Set oldest reflog time to preserve.
	 *
	 * @param cutTime
	 *            oldest log time to preserve. Entries whose timestamps are
	 *            {@code >= cutTime} will be copied into the output file. Log
	 *            entries that predate {@code cutTime} will be discarded.
	 * @return {@code this}
	 */
	public virtual ReftableCompactor SetReflogExpireOlderThan(Instant cutTime) {
		reflogExpireOldestReflogTime = cutTime;
		return this;
	}

	/*
	 * Add all of the tables, in the specified order.
	 *
	 * @param readers
	 *            tables to compact. Tables should be ordered oldest first/most
	 *            recent last so that the more recent tables can shadow the
	 *            older results. Caller is responsible for closing the readers.
	 * @throws java.io.IOException
	 *             update indexes of a reader cannot be accessed.
	 */
	public virtual void AddAll(List<ReftableReader> readers) {
		foreach (ReftableReader r in readers) {
			tables.Add(r);
		}
	}

	/*
	 * Write a compaction to {@code out}.
	 *
	 * @throws java.io.IOException
	 *             if tables cannot be read, or cannot be written.
	 */
	public virtual void Compact() {
		MergedReftable mr = new MergedReftable(new ArrayList<ReftableReader>(tables));
		mr.SetIncludeDeletes(includeDeletes);
		writer.SetMaxUpdateIndex(mr.MaxUpdateIndex());
		writer.SetMinUpdateIndex(mr.MinUpdateIndex());
		writer.Begin();
		MergeRefs(mr);
		MergeLogs(mr);
		writer.Finish();
		stats = writer.GetStats();
	}

	/*
	 * Get statistics of the last written reftable.
	 *
	 * @return statistics of the last written reftable.
	 */
	public virtual ReftableWriter.Stats GetStats() {
		return stats;
	}

	private void MergeRefs(MergedReftable mr) {
		using (RefCursor rc = mr.AllRefs())
		{
			while (rc.Next()) {
				writer.WriteRef(rc.GetRef(), rc.GetRef().GetUpdateIndex());
			}
		}
	}

	private void MergeLogs(MergedReftable mr) {
		if (reflogExpireOldestReflogTime == Instant.MAX) {
			return;
		}
		using (LogCursor lc = mr.AllLogs())
		{
			while (lc.Next()) {
				long updateIndex = lc.GetUpdateIndex();
				if (updateIndex > reflogExpireMaxUpdateIndex || updateIndex < reflogExpireMinUpdateIndex) {
					continue;
				}
				string refName = lc.GetRefName();
				ReflogEntry log = lc.GetReflogEntry();
				if (log == null) {
					if (includeDeletes) {
						writer.DeleteLog(refName, updateIndex);
					}
					continue;
				}
				PersonIdent who = log.GetWho();
				if (who.GetWhenAsInstant().CompareTo(reflogExpireOldestReflogTime) >= 0) {
					writer.WriteLog(refName, updateIndex, who, log.GetOldId(), log.GetNewId(), log.GetComment());
				}
			}
		}
	}
}
