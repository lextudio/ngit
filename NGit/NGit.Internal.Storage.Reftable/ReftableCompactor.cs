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
using IReflogEntry = NGit.IReflogEntry;
using PersonIdent = NGit.PersonIdent;

/// <summary>Merges reftables and compacts them into a single output.</summary>
/// <remarks>
/// <para>
/// For a partial compaction callers should <see cref="ReftableCompactor.SetIncludeDeletes"/>
/// to <c>true</c> to ensure the new reftable continues to use a delete marker
/// to shadow any lower reftable that may have the reference present.
/// </para><para>
/// By default all log entries within the range defined by
/// <see cref="ReftableCompactor.SetReflogExpireMinUpdateIndex"/> and
/// <see cref="ReftableCompactor.SetReflogExpireMaxUpdateIndex"/> are copied, even if no
/// references in the output file match the log records. Callers may truncate the
/// log to a more recent time horizon with
/// <see cref="ReftableCompactor.SetReflogExpireOlderThan"/>, or disable the log
/// altogether with <c>setReflogExpireOldestReflogTime(Instant.MAX)</c>.</para>
/// </remarks>
public class ReftableCompactor {
	private readonly ReftableWriter writer;

	private readonly ArrayDeque<ReftableReader> tables = new ArrayDeque<ReftableReader>();

	private bool includeDeletes;

	private long reflogExpireMinUpdateIndex = 0;

	private long reflogExpireMaxUpdateIndex = Long.MAX_VALUE;

	private Instant reflogExpireOldestReflogTime = Instant.EPOCH;

	private ReftableWriter.Stats stats;

	/// <summary>Creates a new compactor.</summary>
	/// <param name="out">
	/// stream to write the compacted tables to. Caller is responsible
	///            for closing <c>out</c>.
	/// </param>
	public ReftableCompactor(OutputStream @out) {
		writer = new ReftableWriter(@out);
	}

	/// <summary>Set configuration for the reftable.</summary>
	/// <param name="cfg">configuration for the reftable.</param>
	/// <returns><c>this</c></returns>
	public virtual ReftableCompactor SetConfig(ReftableConfig cfg) {
		writer.SetConfig(cfg);
		return this;
	}

	/// <summary>
	/// Whether to include deletions in the output, which may be necessary for
	/// partial compaction.
	/// </summary>
	/// <param name="deletes">
	/// <c>true</c> to include deletions in the output, which may be
	///            necessary for partial compaction.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual ReftableCompactor SetIncludeDeletes(bool deletes) {
		includeDeletes = deletes;
		return this;
	}

	/// <summary>
	/// Set the minimum update index for log entries that appear in the compacted
	/// reftable.
	/// </summary>
	/// <param name="min">
	/// the minimum update index for log entries that appear in the
	///            compacted reftable. This should be 1 higher than the prior
	///            reftable's <c>maxUpdateIndex</c> if this table will be used
	///            in a stack.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual ReftableCompactor SetReflogExpireMinUpdateIndex(long min) {
		reflogExpireMinUpdateIndex = min;
		return this;
	}

	/// <summary>
	/// Set the maximum update index for log entries that appear in the compacted
	/// reftable.
	/// </summary>
	/// <param name="max">
	/// the maximum update index for log entries that appear in the
	///            compacted reftable. This should be at least 1 higher than the
	///            prior reftable's <c>maxUpdateIndex</c> if this table will be
	///            used in a stack.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual ReftableCompactor SetReflogExpireMaxUpdateIndex(long max) {
		reflogExpireMaxUpdateIndex = max;
		return this;
	}

	/// <summary>Set oldest reflog time to preserve.</summary>
	/// <param name="timeMillis">
	/// oldest log time to preserve. Entries whose timestamps are
	///            <c>&gt;= timeMillis</c> will be copied into the output file. Log
	///            entries that predate <c>timeMillis</c> will be discarded.
	///            Specified in Java standard milliseconds since the epoch.
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>Deprecated. Use <see cref="ReftableCompactor.SetReflogExpireOlderThan"/> instead</remarks>
	public virtual ReftableCompactor SetReflogExpireOldestReflogTimeMillis(long timeMillis) {
		return SetReflogExpireOlderThan(timeMillis == Long.MAX_VALUE ? Instant.MAX : Instant.OfEpochMilli(timeMillis));
	}

	/// <summary>Set oldest reflog time to preserve.</summary>
	/// <param name="cutTime">
	/// oldest log time to preserve. Entries whose timestamps are
	///            <c>&gt;= cutTime</c> will be copied into the output file. Log
	///            entries that predate <c>cutTime</c> will be discarded.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual ReftableCompactor SetReflogExpireOlderThan(Instant cutTime) {
		reflogExpireOldestReflogTime = cutTime;
		return this;
	}

	/// <summary>Add all of the tables, in the specified order.</summary>
	/// <param name="readers">
	/// tables to compact. Tables should be ordered oldest first/most
	///            recent last so that the more recent tables can shadow the
	///            older results. Caller is responsible for closing the readers.
	/// </param>
	/// <exception cref="System.IO.IOException">update indexes of a reader cannot be accessed.</exception>
	public virtual void AddAll(List<ReftableReader> readers) {
		foreach (ReftableReader r in readers) {
			tables.Add(r);
		}
	}

	/// <summary>Write a compaction to <c>out</c>.</summary>
	/// <exception cref="System.IO.IOException">if tables cannot be read, or cannot be written.</exception>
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

	/// <summary>Get statistics of the last written reftable.</summary>
	/// <value>statistics of the last written reftable.</value>
	public virtual ReftableWriter.Stats Stats => stats;

	private void MergeRefs(MergedReftable mr) {
		using (RefCursor rc = mr.AllRefs())
		{
			while (rc.Next()) {
				writer.WriteRef(rc.Ref, rc.Ref.UpdateIndex);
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
				long updateIndex = lc.UpdateIndex;
				if (updateIndex > reflogExpireMaxUpdateIndex || updateIndex < reflogExpireMinUpdateIndex) {
					continue;
				}
				string refName = lc.RefName;
				IReflogEntry log = lc.ReflogEntry;
				if (log == null) {
					if (includeDeletes) {
						writer.DeleteLog(refName, updateIndex);
					}
					continue;
				}
				PersonIdent who = log.Who;
				if (who.WhenAsInstant.CompareTo(reflogExpireOldestReflogTime) >= 0) {
					writer.WriteLog(refName, updateIndex, who, log.OldId, log.NewId, log.Comment);
				}
			}
		}
	}
}
