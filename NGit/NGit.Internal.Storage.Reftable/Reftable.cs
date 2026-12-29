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
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using SymbolicRef = NGit.SymbolicRef;

/*
 * Abstract table of references.
 */
public abstract class Reftable {
	/*
	 * References to convert into a reftable
	 *
	 * @param refs
	 *            references to convert into a reftable; may be empty.
	 * @return a reader for the supplied references.
	 */
	public static Reftable From(Collection<Ref> refs) {
		try {
			ReftableConfig cfg = new ReftableConfig();
			cfg.SetIndexObjects(false);
			cfg.SetAlignBlocks(false);
			ByteArrayOutputStream buf = new ByteArrayOutputStream();
			(new ReftableWriter(buf)).SetConfig(cfg).Begin().SortAndWriteRefs(refs).Finish();
			return new ReftableReader(BlockSource.From(buf.ToByteArray()));
		}
		catch (System.IO.IOException e) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
		}
	}

	/* {@code true} if deletions should be included in results. */
	protected internal bool includeDeletes;

	/*
	 * Whether deleted references will be returned.
	 *
	 * @param deletes
	 *            if {@code true} deleted references will be returned. If
	 *            {@code false} (default behavior), deleted references will be
	 *            skipped, and not returned.
	 */
	public virtual void SetIncludeDeletes(bool deletes) {
		includeDeletes = deletes;
	}

	/*
	 * Get the maximum update index for ref entries that appear in this
	 * reftable.
	 *
	 * @return the maximum update index for ref entries that appear in this
	 *         reftable.
	 * @throws java.io.IOException
	 *             file cannot be read.
	 */
	public abstract long MaxUpdateIndex();

	/*
	 * Get the minimum update index for ref entries that appear in this
	 * reftable.
	 *
	 * @return the minimum update index for ref entries that appear in this
	 *         reftable.
	 * @throws java.io.IOException
	 *             file cannot be read.
	 */
	public abstract long MinUpdateIndex();

	/*
	 * Seek to the first reference, to iterate in order.
	 *
	 * @return cursor to iterate.
	 * @throws java.io.IOException
	 *             if references cannot be read.
	 */
	public abstract RefCursor AllRefs();

	/*
	 * Seek to a reference.
	 * <p>
	 * This method will seek to the reference {@code refName}. If present, the
	 * returned cursor will iterate exactly one entry. If not found, an empty
	 * cursor is returned.
	 *
	 * @param refName
	 *            reference name.
	 * @return cursor to iterate; empty cursor if no references match.
	 * @throws java.io.IOException
	 *             if references cannot be read.
	 */
	public abstract RefCursor SeekRef(string refName);

	/*
	 * Seek references with prefix.
	 * <p>
	 * The method will seek all the references starting with {@code prefix} as a
	 * prefix. If no references start with this prefix, an empty cursor is
	 * returned.
	 *
	 * @param prefix
	 *            prefix to find.
	 * @return cursor to iterate; empty cursor if no references match.
	 * @throws java.io.IOException
	 *             if references cannot be read.
	 */
	public abstract RefCursor SeekRefsWithPrefix(string prefix);

	/*
	 * Match references pointing to a specific object.
	 *
	 * @param id
	 *            object to find.
	 * @return cursor to iterate; empty cursor if no references match.
	 * @throws java.io.IOException
	 *             if references cannot be read.
	 */
	public abstract RefCursor ByObjectId(AnyObjectId id);

	/*
	 * Whether this reftable can do a fast SHA1 =&gt; ref lookup
	 *
	 * @return whether this reftable can do a fast SHA1 =&gt; ref lookup.
	 * @throws IOException
	 *             on I/O problems.
	 */
	public abstract bool HasObjectMap();

	/*
	 * Seek reader to read log records.
	 *
	 * @return cursor to iterate; empty cursor if no logs are present.
	 * @throws java.io.IOException
	 *             if logs cannot be read.
	 */
	public abstract LogCursor AllLogs();

	/*
	 * Read a single reference's log.
	 *
	 * @param refName
	 *            exact name of the reference whose log to read.
	 * @return cursor to iterate; empty cursor if no logs match.
	 * @throws java.io.IOException
	 *             if logs cannot be read.
	 */
	public virtual LogCursor SeekLog(string refName) {
		return SeekLog(refName, Long.MAX_VALUE);
	}

	/*
	 * Seek to an update index in a reference's log.
	 *
	 * @param refName
	 *            exact name of the reference whose log to read.
	 * @param updateIndex
	 *            most recent index to return first in the log cursor. Log
	 *            records at or before {@code updateIndex} will be returned.
	 * @return cursor to iterate; empty cursor if no logs match.
	 * @throws java.io.IOException
	 *             if logs cannot be read.
	 */
	public abstract LogCursor SeekLog(string refName, long updateIndex);

	/*
	 * Lookup a reference, or null if not found.
	 *
	 * @param refName
	 *            reference name to find.
	 * @return the reference, or {@code null} if not found.
	 * @throws java.io.IOException
	 *             if references cannot be read.
	 */
	public virtual Ref ExactRef(string refName) {
		using (RefCursor rc = SeekRef(refName))
		{
			return rc.Next() ? rc.GetRef() : null;
		}
	}

	/*
	 * Test if a reference exists.
	 *
	 * @param refName
	 *            reference name or subtree to find.
	 * @return {@code true} if the reference exists.
	 * @throws java.io.IOException
	 *             if references cannot be read.
	 */
	public virtual bool HasRef(string refName) {
		using (RefCursor rc = SeekRef(refName))
		{
			return rc.Next();
		}
	}

	/*
	 * Test if any reference starts with {@code prefix} as a prefix.
	 *
	 * @param prefix
	 *            prefix to find.
	 * @return {@code true} if at least one reference exists with prefix.
	 * @throws java.io.IOException
	 *             if references cannot be read.
	 */
	public virtual bool HasRefsWithPrefix(string prefix) {
		using (RefCursor rc = SeekRefsWithPrefix(prefix))
		{
			return rc.Next();
		}
	}

	/*
	 * Test if any reference directly refers to the object.
	 *
	 * @param id
	 *            ObjectId to find.
	 * @return {@code true} if any reference exists directly referencing
	 *         {@code id}, or a annotated tag that peels to {@code id}.
	 * @throws java.io.IOException
	 *             if references cannot be read.
	 */
	public virtual bool HasId(AnyObjectId id) {
		using (RefCursor rc = ByObjectId(id))
		{
			return rc.Next();
		}
	}

	/*
	 * Resolve a symbolic reference to populate its value.
	 *
	 * @param symref
	 *            reference to resolve.
	 * @return resolved {@code symref}, or {@code null}.
	 * @throws java.io.IOException
	 *             if references cannot be read.
	 */
	public virtual Ref Resolve(Ref symref) {
		return Resolve(symref, 0);
	}

	private Ref Resolve(Ref @ref, int depth) {
		if (!@ref.IsSymbolic()) {
			return @ref;
		}
		Ref dst = @ref.GetTarget();
		if (RefDatabase.MAX_SYMBOLIC_REF_DEPTH <= depth) {
			return null;
			// claim it doesn't exist
		}
		dst = ExactRef(dst.GetName());
		if (dst == null) {
			return @ref;
		}
		dst = Resolve(dst, depth + 1);
		if (dst == null) {
			return null;
			// claim it doesn't exist
		}
		return new SymbolicRef(@ref.GetName(), dst, @ref.GetUpdateIndex());
	}
}
