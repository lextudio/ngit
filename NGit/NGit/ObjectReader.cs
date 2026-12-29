/*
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
using BitmappedObjectReachabilityChecker = NGit.Internal.Revwalk.BitmappedObjectReachabilityChecker;
using BitmappedReachabilityChecker = NGit.Internal.Revwalk.BitmappedReachabilityChecker;
using CommitGraph = NGit.Internal.Storage.Commitgraph.CommitGraph;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectReachabilityChecker = NGit.Revwalk.ObjectReachabilityChecker;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PedestrianObjectReachabilityChecker = NGit.Internal.Revwalk.PedestrianObjectReachabilityChecker;
using PedestrianReachabilityChecker = NGit.Internal.Revwalk.PedestrianReachabilityChecker;
using ReachabilityChecker = NGit.Revwalk.ReachabilityChecker;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Reads an {@link org.eclipse.jgit.lib.ObjectDatabase} for a single thread.
 * <p>
 * Readers that can support efficient reuse of pack encoded objects should also
 * implement the companion interface
 * {@link org.eclipse.jgit.internal.storage.pack.ObjectReuseAsIs}.
 */
public abstract class ObjectReader : AutoCloseable {
	/* Type hint indicating the caller doesn't know the type. */
	public const int OBJ_ANY = -1;

	/*
	 * The threshold at which a file will be streamed rather than loaded
	 * entirely into memory.
	 * @since 4.6
	 */
	protected internal int streamFileThreshold;

	/*
	 * Construct a new reader from the same data.
	 * <p>
	 * Applications can use this method to build a new reader from the same data
	 * source, but for an different thread.
	 *
	 * @return a brand new reader, using the same data source.
	 */
	public abstract ObjectReader NewReader();

	/*
	 * Obtain a unique abbreviation (prefix) of an object SHA-1.
	 *
	 * This method uses a reasonable default for the minimum length. Callers who
	 * don't care about the minimum length should prefer this method.
	 *
	 * The returned abbreviation would expand back to the argument ObjectId when
	 * passed to {@link #resolve(AbbreviatedObjectId)}, assuming no new objects
	 * are added to this repository between calls.
	 *
	 * @param objectId
	 *            object identity that needs to be abbreviated.
	 * @return SHA-1 abbreviation.
	 * @throws java.io.IOException
	 *             the object store cannot be read.
	 */
	public virtual AbbreviatedObjectId Abbreviate(AnyObjectId objectId) {
		return Abbreviate(objectId, Constants.OBJECT_ID_ABBREV_STRING_LENGTH);
	}

	/*
	 * Obtain a unique abbreviation (prefix) of an object SHA-1.
	 *
	 * The returned abbreviation would expand back to the argument ObjectId when
	 * passed to {@link #resolve(AbbreviatedObjectId)}, assuming no new objects
	 * are added to this repository between calls.
	 *
	 * The default implementation of this method abbreviates the id to the
	 * minimum length, then resolves it to see if there are multiple results.
	 * When multiple results are found, the length is extended by 1 and resolve
	 * is tried again.
	 *
	 * @param objectId
	 *            object identity that needs to be abbreviated.
	 * @param len
	 *            minimum length of the abbreviated string. Must be in the range
	 *            [2, {@value Constants#OBJECT_ID_STRING_LENGTH}].
	 * @return SHA-1 abbreviation. If no matching objects exist in the
	 *         repository, the abbreviation will match the minimum length.
	 * @throws java.io.IOException
	 *             the object store cannot be read.
	 */
	public virtual AbbreviatedObjectId Abbreviate(AnyObjectId objectId, int len) {
		if (len == Constants.OBJECT_ID_STRING_LENGTH) {
			return AbbreviatedObjectId.FromObjectId(objectId);
		}
		AbbreviatedObjectId abbrev = objectId.Abbreviate(len);
		Collection<ObjectId> matches = Resolve(abbrev);
		while (1 < matches.Size() && len < Constants.OBJECT_ID_STRING_LENGTH) {
			abbrev = objectId.Abbreviate(++len);
			List<ObjectId> n = new ArrayList<ObjectId>(8);
			foreach (ObjectId candidate in matches) {
				if (abbrev.PrefixCompare(candidate) == 0) {
					n.Add(candidate);
				}
			}
			if (1 < n.Size()) {
				matches = n;
			}
			else {
				matches = Resolve(abbrev);
			}
		}
		return abbrev;
	}

	/*
	 * Resolve an abbreviated ObjectId to its full form.
	 *
	 * This method searches for an ObjectId that begins with the abbreviation,
	 * and returns at least some matching candidates.
	 *
	 * If the returned collection is empty, no objects start with this
	 * abbreviation. The abbreviation doesn't belong to this repository, or the
	 * repository lacks the necessary objects to complete it.
	 *
	 * If the collection contains exactly one member, the abbreviation is
	 * (currently) unique within this database. There is a reasonably high
	 * probability that the returned id is what was previously abbreviated.
	 *
	 * If the collection contains 2 or more members, the abbreviation is not
	 * unique. In this case the implementation is only required to return at
	 * least 2 candidates to signal the abbreviation has conflicts. User
	 * friendly implementations should return as many candidates as reasonably
	 * possible, as the caller may be able to disambiguate further based on
	 * context. However since databases can be very large (e.g. 10 million
	 * objects) returning 625,000 candidates for the abbreviation "0" is simply
	 * unreasonable, so implementors should draw the line at around 256 matches.
	 *
	 * @param id
	 *            abbreviated id to resolve to a complete identity. The
	 *            abbreviation must have a length of at least 2.
	 * @return candidates that begin with the abbreviated identity.
	 * @throws java.io.IOException
	 *             the object store cannot be read.
	 */
	public abstract Collection<ObjectId> Resolve(AbbreviatedObjectId id);

	/*
	 * Does the requested object exist in this database?
	 *
	 * @param objectId
	 *            identity of the object to test for existence of.
	 * @return true if the specified object is stored in this database.
	 * @throws java.io.IOException
	 *             the object store cannot be accessed.
	 */
	public virtual bool Has(AnyObjectId objectId) {
		return Has(objectId, OBJ_ANY);
	}

	/*
	 * Does the requested object exist in this database?
	 *
	 * @param objectId
	 *            identity of the object to test for existence of.
	 * @param typeHint
	 *            hint about the type of object being requested, e.g.
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_BLOB};
	 *            {@link #OBJ_ANY} if the object type is not known, or does not
	 *            matter to the caller.
	 * @return true if the specified object is stored in this database.
	 * @throws IncorrectObjectTypeException
	 *             typeHint was not OBJ_ANY, and the object's actual type does
	 *             not match typeHint.
	 * @throws java.io.IOException
	 *             the object store cannot be accessed.
	 */
	public virtual bool Has(AnyObjectId objectId, int typeHint) {
		try {
			Open(objectId, typeHint);
			return true;
		}
		catch (MissingObjectException notFound) {
			return false;
		}
	}

	/*
	 * Open an object from this database.
	 *
	 * @param objectId
	 *            identity of the object to open.
	 * @return a {@link org.eclipse.jgit.lib.ObjectLoader} for accessing the
	 *         object.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object does not exist.
	 * @throws java.io.IOException
	 *             the object store cannot be accessed.
	 */
	public virtual ObjectLoader Open(AnyObjectId objectId) {
		return Open(objectId, OBJ_ANY);
	}

	/*
	 * Open an object from this database.
	 *
	 * @param objectId
	 *            identity of the object to open.
	 * @param typeHint
	 *            hint about the type of object being requested, e.g.
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_BLOB};
	 *            {@link #OBJ_ANY} if the object type is not known, or does not
	 *            matter to the caller.
	 * @return a {@link org.eclipse.jgit.lib.ObjectLoader} for accessing the
	 *         object.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object does not exist.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             typeHint was not OBJ_ANY, and the object's actual type does
	 *             not match typeHint.
	 * @throws java.io.IOException
	 *             the object store cannot be accessed.
	 */
	public abstract ObjectLoader Open(AnyObjectId objectId, int typeHint);

	/*
	 * Returns IDs for those commits which should be considered as shallow.
	 *
	 * @return IDs of shallow commits
	 * @throws java.io.IOException
	 *             if an error occurred
	 */
	public abstract Set<ObjectId> GetShallowCommits();

	internal sealed class AsyncObjectLoaderQueue_1<T> : AsyncObjectLoaderQueue<T> where T : ObjectId {
		internal AsyncObjectLoaderQueue_1(ObjectReader outer_, Iterator<T> val_idItr) {
			this.outer_ = outer_;
			this.val_idItr = val_idItr;
		}

		internal T cur;

		public bool Next() {
			if (val_idItr.HasNext()) {
				cur = val_idItr.Next();
				return true;
			}
			return false;
		}

		public T GetCurrent() {
			return cur;
		}

		public ObjectId GetObjectId() {
			return cur;
		}

		public ObjectLoader Open() {
			return this.outer_.Open(cur, OBJ_ANY);
		}

		public bool Cancel(bool mayInterruptIfRunning) {
			return true;
		}

		public void Release() {
			// Since we are sequential by default, we don't
			// have any state to clean up if we terminate early.
		}

		internal readonly Iterator<T> val_idItr;

		internal readonly ObjectReader outer_;
	}

	/*
	 * Asynchronous object opening.
	 *
	 * @param <T>
	 *            type of {@code ObjectId}
	 * @param objectIds
	 *            objects to open from the object store. The supplied collection
	 *            must not be modified until the queue has finished.
	 * @param reportMissing
	 *            if true missing objects are reported by calling failure with a
	 *            MissingObjectException. This may be more expensive for the
	 *            implementation to guarantee. If false the implementation may
	 *            choose to report MissingObjectException, or silently skip over
	 *            the object with no warning.
	 * @return queue to read the objects from.
	 */
	public virtual AsyncObjectLoaderQueue<T> Open<T>(Iterable<T> objectIds, bool reportMissing) where T : ObjectId {
		Iterator<T> idItr = objectIds.Iterator();
		return new AsyncObjectLoaderQueue_1<T>(this, idItr);
	}

	/*
	 * Get only the size of an object.
	 * <p>
	 * The default implementation of this method opens an ObjectLoader.
	 * Databases are encouraged to override this if a faster access method is
	 * available to them.
	 *
	 * @param objectId
	 *            identity of the object to open.
	 * @param typeHint
	 *            hint about the type of object being requested, e.g.
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_BLOB};
	 *            {@link #OBJ_ANY} if the object type is not known, or does not
	 *            matter to the caller.
	 * @return size of object in bytes.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object does not exist.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             typeHint was not OBJ_ANY, and the object's actual type does
	 *             not match typeHint.
	 * @throws java.io.IOException
	 *             the object store cannot be accessed.
	 */
	public virtual long GetObjectSize(AnyObjectId objectId, int typeHint) {
		return Open(objectId, typeHint).GetSize();
	}

	/*
	 * Check if the object size is less or equal than certain value
	 *
	 * By default, it reads the object from storage to get the size. Subclasses
	 * can implement more efficient lookups.
	 *
	 * @param objectId
	 *            identity of the object to open.
	 * @param typeHint
	 *            hint about the type of object being requested, e.g.
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_BLOB};
	 *            {@link #OBJ_ANY} if the object type is not known, or does not
	 *            matter to the caller.
	 * @param size
	 *            threshold value for the size of the object in bytes.
	 * @return true if the object size is equal or smaller than the threshold
	 *         value
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object does not exist.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             typeHint was not OBJ_ANY, and the object's actual type does
	 *             not match typeHint.
	 * @throws java.io.IOException
	 *             the object store cannot be accessed.
	 *
	 * @since 6.4
	 */
	public virtual bool IsNotLargerThan(AnyObjectId objectId, int typeHint, long size) {
		return Open(objectId, typeHint).GetSize() <= size;
	}

	internal sealed class AsyncObjectSizeQueue_2<T> : AsyncObjectSizeQueue<T> where T : ObjectId {
		internal AsyncObjectSizeQueue_2(ObjectReader outer_, Iterator<T> val_idItr) {
			this.outer_ = outer_;
			this.val_idItr = val_idItr;
		}

		internal T cur;

		internal long sz;

		public bool Next() {
			if (val_idItr.HasNext()) {
				cur = val_idItr.Next();
				sz = outer_.GetObjectSize(cur, OBJ_ANY);
				return true;
			}
			return false;
		}

		public T GetCurrent() {
			return cur;
		}

		public ObjectId GetObjectId() {
			return cur;
		}

		public long GetSize() {
			return sz;
		}

		public bool Cancel(bool mayInterruptIfRunning) {
			return true;
		}

		public void Release() {
			// Since we are sequential by default, we don't
			// have any state to clean up if we terminate early.
		}

		internal readonly Iterator<T> val_idItr;

		internal readonly ObjectReader outer_;
	}

	/*
	 * Asynchronous object size lookup.
	 *
	 * @param <T>
	 *            type of {@code ObjectId}
	 * @param objectIds
	 *            objects to get the size of from the object store. The supplied
	 *            collection must not be modified until the queue has finished.
	 * @param reportMissing
	 *            if true missing objects are reported by calling failure with a
	 *            MissingObjectException. This may be more expensive for the
	 *            implementation to guarantee. If false the implementation may
	 *            choose to report MissingObjectException, or silently skip over
	 *            the object with no warning.
	 * @return queue to read object sizes from.
	 */
	public virtual AsyncObjectSizeQueue<T> GetObjectSize<T>(Iterable<T> objectIds, bool reportMissing) where T : ObjectId {
		Iterator<T> idItr = objectIds.Iterator();
		return new AsyncObjectSizeQueue_2<T>(this, idItr);
	}

	/*
	 * Advise the reader to avoid unreachable objects.
	 * <p>
	 * While enabled the reader will skip over anything previously proven to be
	 * unreachable. This may be dangerous in the face of concurrent writes.
	 *
	 * @param avoid
	 *            true to avoid unreachable objects.
	 * @since 3.0
	 */
	public virtual void SetAvoidUnreachableObjects(bool avoid) {
		// Do nothing by default.
	}

	/*
	 * An index that can be used to speed up ObjectWalks.
	 *
	 * @return the index or null if one does not exist.
	 * @throws java.io.IOException
	 *             when the index fails to load
	 * @since 3.0
	 */
	public virtual BitmapIndex GetBitmapIndex() {
		return null;
	}

	/*
	 * Create a reachability checker that will use bitmaps if possible.
	 *
	 * @param rw
	 *            revwalk for use by the reachability checker
	 * @return the most efficient reachability checker for this repository.
	 * @throws IOException
	 *             if it cannot open any of the underlying indices.
	 *
	 * @since 5.11
	 */
	public virtual ReachabilityChecker CreateReachabilityChecker(RevWalk rw) {
		if (GetBitmapIndex() != null) {
			return new BitmappedReachabilityChecker(rw);
		}
		return new PedestrianReachabilityChecker(true, rw);
	}

	/*
	 * Create an object reachability checker that will use bitmaps if possible.
	 *
	 * This reachability checker accepts any object as target. For checks
	 * exclusively between commits, use
	 * {@link #createReachabilityChecker(RevWalk)}.
	 *
	 * @param ow
	 *            objectwalk for use by the reachability checker
	 * @return the most efficient object reachability checker for this
	 *         repository.
	 *
	 * @throws IOException
	 *             if it cannot open any of the underlying indices.
	 *
	 * @since 5.11
	 */
	public virtual ObjectReachabilityChecker CreateObjectReachabilityChecker(ObjectWalk ow) {
		if (GetBitmapIndex() != null) {
			return new BitmappedObjectReachabilityChecker(ow);
		}
		return new PedestrianObjectReachabilityChecker(ow);
	}

	/*
	 * Get the commit-graph for this repository if available.
	 * <p>
	 * The commit graph can be created/modified/deleted while the repository is
	 * open and specific implementations decide when to refresh it.
	 *
	 * @return the commit-graph or empty if the commit-graph does not exist or
	 *         is invalid; always returns empty when core.commitGraph is false
	 *         (default is
	 *         {@value org.eclipse.jgit.lib.CoreConfig#DEFAULT_COMMIT_GRAPH_ENABLE}).
	 *
	 * @throws IOException
	 *             if it cannot open any of the underlying commit graph.
	 *
	 * @since 6.5
	 */
	public virtual Optional<CommitGraph> GetCommitGraph() {
		return Optional.Empty<CommitGraph>();
	}

	/*
	 * Get the {@link org.eclipse.jgit.lib.ObjectInserter} from which this
	 * reader was created using {@code inserter.newReader()}
	 *
	 * @return the {@link org.eclipse.jgit.lib.ObjectInserter} from which this
	 *         reader was created using {@code inserter.newReader()}, or null if
	 *         this reader was not created from an inserter.
	 * @since 4.4
	 */
	public virtual ObjectInserter GetCreatedFromInserter() {
		return null;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Release any resources used by this reader.
	 * <p>
	 * A reader that has been released can be used again, but may need to be
	 * released after the subsequent usage.
	 *
	 * @since 4.0
	 */
	public abstract void Close();

	/*
	 * Sets the threshold at which a file will be streamed rather than loaded
	 * entirely into memory
	 *
	 * @param threshold
	 *            the new threshold
	 * @since 4.6
	 */
	public virtual void SetStreamFileThreshold(int threshold) {
		streamFileThreshold = threshold;
	}

	/*
	 * Returns the threshold at which a file will be streamed rather than loaded
	 * entirely into memory
	 *
	 * @return the threshold in bytes
	 * @since 4.6
	 */
	public virtual int GetStreamFileThreshold() {
		return streamFileThreshold;
	}

	/*
	 * Wraps a delegate ObjectReader.
	 *
	 * @since 4.4
	 */
	public abstract class Filter : ObjectReader {
		/*
		 * Get delegate ObjectReader to handle all processing
		 *
		 * @return delegate ObjectReader to handle all processing.
		 * @since 4.4
		 */
		protected internal abstract ObjectReader Delegate();

		public override ObjectReader NewReader() {
			return Delegate().NewReader();
		}

		public override AbbreviatedObjectId Abbreviate(AnyObjectId objectId) {
			return Delegate().Abbreviate(objectId);
		}

		public override AbbreviatedObjectId Abbreviate(AnyObjectId objectId, int len) {
			return Delegate().Abbreviate(objectId, len);
		}

		public override Collection<ObjectId> Resolve(AbbreviatedObjectId id) {
			return Delegate().Resolve(id);
		}

		public override bool Has(AnyObjectId objectId) {
			return Delegate().Has(objectId);
		}

		public override bool Has(AnyObjectId objectId, int typeHint) {
			return Delegate().Has(objectId, typeHint);
		}

		public override ObjectLoader Open(AnyObjectId objectId) {
			return Delegate().Open(objectId);
		}

		public override ObjectLoader Open(AnyObjectId objectId, int typeHint) {
			return Delegate().Open(objectId, typeHint);
		}

		public override Set<ObjectId> GetShallowCommits() {
			return Delegate().GetShallowCommits();
		}

		public override AsyncObjectLoaderQueue<T> Open<T>(Iterable<T> objectIds, bool reportMissing) {
			return Delegate().Open<T>(objectIds, reportMissing);
		}

		public override long GetObjectSize(AnyObjectId objectId, int typeHint) {
			return Delegate().GetObjectSize(objectId, typeHint);
		}

		public override AsyncObjectSizeQueue<T> GetObjectSize<T>(Iterable<T> objectIds, bool reportMissing) {
			return Delegate().GetObjectSize<T>(objectIds, reportMissing);
		}

		public override void SetAvoidUnreachableObjects(bool avoid) {
			Delegate().SetAvoidUnreachableObjects(avoid);
		}

		public override BitmapIndex GetBitmapIndex() {
			return Delegate().GetBitmapIndex();
		}

		public override Optional<CommitGraph> GetCommitGraph() {
			return Delegate().GetCommitGraph();
		}

		public override ObjectInserter GetCreatedFromInserter() {
			return Delegate().GetCreatedFromInserter();
		}

		public override void Close() {
			Delegate().Close();
		}
	}
}
