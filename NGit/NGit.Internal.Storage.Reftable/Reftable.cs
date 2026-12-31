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
using AnyObjectId = NGit.AnyObjectId;
using BlockSource = NGit.Internal.Storage.Io.BlockSource;
using IRef = NGit.IRef;
using RefDatabase = NGit.RefDatabase;
using SymbolicRef = NGit.SymbolicRef;

/// <summary>Abstract table of references.</summary>
public abstract class Reftable {
	/// <summary>References to convert into a reftable</summary>
	/// <param name="refs">references to convert into a reftable; may be empty.</param>
	/// <returns>a reader for the supplied references.</returns>
	public static Reftable From(Collection<IRef> refs) {
		try {
			ReftableConfig cfg = new ReftableConfig();
			cfg.IsIndexObjects = false;
			cfg.IsAlignBlocks = false;
			ByteArrayOutputStream buf = new ByteArrayOutputStream();
			(new ReftableWriter(buf)).SetConfig(cfg).Begin().SortAndWriteRefs(refs).Finish();
			return new ReftableReader(BlockSource.From(buf.ToByteArray()));
		}
		catch (System.IO.IOException e) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
		}
	}

	/// <summary><c>true</c> if deletions should be included in results.</summary>
	protected internal bool includeDeletes;

	/// <summary>Whether deleted references will be returned.</summary>
	/// <param name="deletes">
	/// if <c>true</c> deleted references will be returned. If
	///            <c>false</c> (default behavior), deleted references will be
	///            skipped, and not returned.
	/// </param>
	public virtual void SetIncludeDeletes(bool deletes) {
		includeDeletes = deletes;
	}

	/// <summary>
	/// Get the maximum update index for ref entries that appear in this
	/// reftable.
	/// </summary>
	/// <returns>
	/// the maximum update index for ref entries that appear in this
	///         reftable.
	/// </returns>
	/// <exception cref="System.IO.IOException">file cannot be read.</exception>
	public abstract long MaxUpdateIndex();

	/// <summary>
	/// Get the minimum update index for ref entries that appear in this
	/// reftable.
	/// </summary>
	/// <returns>
	/// the minimum update index for ref entries that appear in this
	///         reftable.
	/// </returns>
	/// <exception cref="System.IO.IOException">file cannot be read.</exception>
	public abstract long MinUpdateIndex();

	/// <summary>Seek to the first reference, to iterate in order.</summary>
	/// <returns>cursor to iterate.</returns>
	/// <exception cref="System.IO.IOException">if references cannot be read.</exception>
	public abstract RefCursor AllRefs();

	/// <summary>Seek to a reference.</summary>
	/// <param name="refName">reference name.</param>
	/// <returns>cursor to iterate; empty cursor if no references match.</returns>
	/// <exception cref="System.IO.IOException">if references cannot be read.</exception>
	/// <remarks>
	/// This method will seek to the reference <c>refName</c>. If present, the
	/// returned cursor will iterate exactly one entry. If not found, an empty
	/// cursor is returned.
	/// </remarks>
	public abstract RefCursor SeekRef(string refName);

	/// <summary>Seek references with prefix.</summary>
	/// <param name="prefix">prefix to find.</param>
	/// <returns>cursor to iterate; empty cursor if no references match.</returns>
	/// <exception cref="System.IO.IOException">if references cannot be read.</exception>
	/// <remarks>
	/// The method will seek all the references starting with <c>prefix</c> as a
	/// prefix. If no references start with this prefix, an empty cursor is
	/// returned.
	/// </remarks>
	public abstract RefCursor SeekRefsWithPrefix(string prefix);

	/// <summary>Match references pointing to a specific object.</summary>
	/// <param name="id">object to find.</param>
	/// <returns>cursor to iterate; empty cursor if no references match.</returns>
	/// <exception cref="System.IO.IOException">if references cannot be read.</exception>
	public abstract RefCursor ByObjectId(AnyObjectId id);

	/// <summary>Whether this reftable can do a fast SHA1 =&gt; ref lookup</summary>
	/// <returns>whether this reftable can do a fast SHA1 =&gt; ref lookup.</returns>
	/// <exception cref="System.IO.IOException">on I/O problems.</exception>
	public abstract bool HasObjectMap();

	/// <summary>Seek reader to read log records.</summary>
	/// <returns>cursor to iterate; empty cursor if no logs are present.</returns>
	/// <exception cref="System.IO.IOException">if logs cannot be read.</exception>
	public abstract LogCursor AllLogs();

	/// <summary>Read a single reference's log.</summary>
	/// <param name="refName">exact name of the reference whose log to read.</param>
	/// <returns>cursor to iterate; empty cursor if no logs match.</returns>
	/// <exception cref="System.IO.IOException">if logs cannot be read.</exception>
	public virtual LogCursor SeekLog(string refName) {
		return SeekLog(refName, Long.MAX_VALUE);
	}

	/// <summary>Seek to an update index in a reference's log.</summary>
	/// <param name="refName">exact name of the reference whose log to read.</param>
	/// <param name="updateIndex">
	/// most recent index to return first in the log cursor. Log
	///            records at or before <c>updateIndex</c> will be returned.
	/// </param>
	/// <returns>cursor to iterate; empty cursor if no logs match.</returns>
	/// <exception cref="System.IO.IOException">if logs cannot be read.</exception>
	public abstract LogCursor SeekLog(string refName, long updateIndex);

	/// <summary>Lookup a reference, or null if not found.</summary>
	/// <param name="refName">reference name to find.</param>
	/// <returns>the reference, or <c>null</c> if not found.</returns>
	/// <exception cref="System.IO.IOException">if references cannot be read.</exception>
	public virtual IRef ExactRef(string refName) {
		using (RefCursor rc = SeekRef(refName))
		{
			return rc.Next() ? rc.Ref : null;
		}
	}

	/// <summary>Test if a reference exists.</summary>
	/// <param name="refName">reference name or subtree to find.</param>
	/// <returns><c>true</c> if the reference exists.</returns>
	/// <exception cref="System.IO.IOException">if references cannot be read.</exception>
	public virtual bool HasRef(string refName) {
		using (RefCursor rc = SeekRef(refName))
		{
			return rc.Next();
		}
	}

	/// <summary>Test if any reference starts with <c>prefix</c> as a prefix.</summary>
	/// <param name="prefix">prefix to find.</param>
	/// <returns><c>true</c> if at least one reference exists with prefix.</returns>
	/// <exception cref="System.IO.IOException">if references cannot be read.</exception>
	public virtual bool HasRefsWithPrefix(string prefix) {
		using (RefCursor rc = SeekRefsWithPrefix(prefix))
		{
			return rc.Next();
		}
	}

	/// <summary>Test if any reference directly refers to the object.</summary>
	/// <param name="id">ObjectId to find.</param>
	/// <returns>
	/// <c>true</c> if any reference exists directly referencing
	///         <c>id</c>, or a annotated tag that peels to <c>id</c>.
	/// </returns>
	/// <exception cref="System.IO.IOException">if references cannot be read.</exception>
	public virtual bool HasId(AnyObjectId id) {
		using (RefCursor rc = ByObjectId(id))
		{
			return rc.Next();
		}
	}

	/// <summary>Resolve a symbolic reference to populate its value.</summary>
	/// <param name="symref">reference to resolve.</param>
	/// <returns>resolved <c>symref</c>, or <c>null</c>.</returns>
	/// <exception cref="System.IO.IOException">if references cannot be read.</exception>
	public virtual IRef Resolve(IRef symref) {
		return Resolve(symref, 0);
	}

	private IRef Resolve(IRef @ref, int depth) {
		if (!@ref.IsSymbolic) {
			return @ref;
		}
		IRef dst = @ref.Target;
		if (RefDatabase.MaxSymbolicRefDepth <= depth) {
			return null;
			// claim it doesn't exist
		}
		dst = ExactRef(dst.Name);
		if (dst == null) {
			return @ref;
		}
		dst = Resolve(dst, depth + 1);
		if (dst == null) {
			return null;
			// claim it doesn't exist
		}
		return new SymbolicRef(@ref.Name, dst, @ref.UpdateIndex);
	}
}
