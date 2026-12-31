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
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectReachabilityChecker = NGit.Revwalk.ObjectReachabilityChecker;
using ObjectReuseAsIs = NGit.Internal.Storage.Pack.ObjectReuseAsIs;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PedestrianObjectReachabilityChecker = NGit.Internal.Revwalk.PedestrianObjectReachabilityChecker;
using PedestrianReachabilityChecker = NGit.Internal.Revwalk.PedestrianReachabilityChecker;
using ReachabilityChecker = NGit.Revwalk.ReachabilityChecker;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Reads an <see cref="ObjectDatabase"/> for a single thread.</summary>
/// <remarks>
/// Readers that can support efficient reuse of pack encoded objects should also
/// implement the companion interface
/// <see cref="ObjectReuseAsIs"/>.
/// </remarks>
public abstract class ObjectReader : AutoCloseable {
	/// <summary>Type hint indicating the caller doesn't know the type.</summary>
	[Sharpen.JavaName("OBJ_ANY")] public const int ObjAny = -1;

	/// <summary>
	/// The threshold at which a file will be streamed rather than loaded
	/// entirely into memory.
	/// </summary>
	protected internal int streamFileThreshold;

	/// <summary>Construct a new reader from the same data.</summary>
	/// <returns>a brand new reader, using the same data source.</returns>
	/// <remarks>
	/// Applications can use this method to build a new reader from the same data
	/// source, but for an different thread.
	/// </remarks>
	public abstract ObjectReader NewReader();

	/// <summary>
	/// Obtain a unique abbreviation (prefix) of an object SHA-1.
	///
	/// This method uses a reasonable default for the minimum length. Callers who
	/// don't care about the minimum length should prefer this method.
	///
	/// The returned abbreviation would expand back to the argument ObjectId when
	/// passed to <see cref="ObjectReader.Resolve"/>, assuming no new objects
	/// are added to this repository between calls.
	/// </summary>
	/// <param name="objectId">object identity that needs to be abbreviated.</param>
	/// <returns>SHA-1 abbreviation.</returns>
	/// <exception cref="System.IO.IOException">the object store cannot be read.</exception>
	public virtual AbbreviatedObjectId Abbreviate(AnyObjectId objectId) {
		return Abbreviate(objectId, Constants.ObjectIdAbbrevStringLength);
	}

	/// <summary>
	/// Obtain a unique abbreviation (prefix) of an object SHA-1.
	///
	/// The returned abbreviation would expand back to the argument ObjectId when
	/// passed to <see cref="ObjectReader.Resolve"/>, assuming no new objects
	/// are added to this repository between calls.
	///
	/// The default implementation of this method abbreviates the id to the
	/// minimum length, then resolves it to see if there are multiple results.
	/// When multiple results are found, the length is extended by 1 and resolve
	/// is tried again.
	/// </summary>
	/// <param name="objectId">object identity that needs to be abbreviated.</param>
	/// <param name="len">
	/// minimum length of the abbreviated string. Must be in the range
	///            [2, <c>Constants#OBJECT_ID_STRING_LENGTH</c>].
	/// </param>
	/// <returns>
	/// SHA-1 abbreviation. If no matching objects exist in the
	///         repository, the abbreviation will match the minimum length.
	/// </returns>
	/// <exception cref="System.IO.IOException">the object store cannot be read.</exception>
	public virtual AbbreviatedObjectId Abbreviate(AnyObjectId objectId, int len) {
		if (len == Constants.ObjectIdStringLength) {
			return AbbreviatedObjectId.FromObjectId(objectId);
		}
		AbbreviatedObjectId abbrev = objectId.Abbreviate(len);
		Collection<ObjectId> matches = Resolve(abbrev);
		while (1 < matches.Size() && len < Constants.ObjectIdStringLength) {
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

	/// <summary>
	/// Resolve an abbreviated ObjectId to its full form.
	///
	/// This method searches for an ObjectId that begins with the abbreviation,
	/// and returns at least some matching candidates.
	///
	/// If the returned collection is empty, no objects start with this
	/// abbreviation. The abbreviation doesn't belong to this repository, or the
	/// repository lacks the necessary objects to complete it.
	///
	/// If the collection contains exactly one member, the abbreviation is
	/// (currently) unique within this database. There is a reasonably high
	/// probability that the returned id is what was previously abbreviated.
	///
	/// If the collection contains 2 or more members, the abbreviation is not
	/// unique. In this case the implementation is only required to return at
	/// least 2 candidates to signal the abbreviation has conflicts. User
	/// friendly implementations should return as many candidates as reasonably
	/// possible, as the caller may be able to disambiguate further based on
	/// context. However since databases can be very large (e.g. 10 million
	/// objects) returning 625,000 candidates for the abbreviation "0" is simply
	/// unreasonable, so implementors should draw the line at around 256 matches.
	/// </summary>
	/// <param name="id">
	/// abbreviated id to resolve to a complete identity. The
	///            abbreviation must have a length of at least 2.
	/// </param>
	/// <returns>candidates that begin with the abbreviated identity.</returns>
	/// <exception cref="System.IO.IOException">the object store cannot be read.</exception>
	public abstract Collection<ObjectId> Resolve(AbbreviatedObjectId id);

	/// <summary>Does the requested object exist in this database?</summary>
	/// <param name="objectId">identity of the object to test for existence of.</param>
	/// <returns>true if the specified object is stored in this database.</returns>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	public virtual bool Has(AnyObjectId objectId) {
		return Has(objectId, ObjAny);
	}

	/// <summary>Does the requested object exist in this database?</summary>
	/// <param name="objectId">identity of the object to test for existence of.</param>
	/// <param name="typeHint">
	/// hint about the type of object being requested, e.g.
	///            <see cref="Constants.ObjBlob"/>;
	///            <see cref="ObjectReader.ObjAny"/> if the object type is not known, or does not
	///            matter to the caller.
	/// </param>
	/// <returns>true if the specified object is stored in this database.</returns>
	/// <exception cref="IncorrectObjectTypeException">
	/// typeHint was not OBJ_ANY, and the object's actual type does
	///             not match typeHint.
	/// </exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	public virtual bool Has(AnyObjectId objectId, int typeHint) {
		try {
			Open(objectId, typeHint);
			return true;
		}
		catch (MissingObjectException notFound) {
			return false;
		}
	}

	/// <summary>Open an object from this database.</summary>
	/// <param name="objectId">identity of the object to open.</param>
	/// <returns>
	/// a <see cref="ObjectLoader"/> for accessing the
	///         object.
	/// </returns>
	/// <exception cref="MissingObjectException">the object does not exist.</exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	public virtual ObjectLoader Open(AnyObjectId objectId) {
		return Open(objectId, ObjAny);
	}

	/// <summary>Open an object from this database.</summary>
	/// <param name="objectId">identity of the object to open.</param>
	/// <param name="typeHint">
	/// hint about the type of object being requested, e.g.
	///            <see cref="Constants.ObjBlob"/>;
	///            <see cref="ObjectReader.ObjAny"/> if the object type is not known, or does not
	///            matter to the caller.
	/// </param>
	/// <returns>
	/// a <see cref="ObjectLoader"/> for accessing the
	///         object.
	/// </returns>
	/// <exception cref="MissingObjectException">the object does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// typeHint was not OBJ_ANY, and the object's actual type does
	///             not match typeHint.
	/// </exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	public abstract ObjectLoader Open(AnyObjectId objectId, int typeHint);

	/// <summary>Returns IDs for those commits which should be considered as shallow.</summary>
	/// <value>IDs of shallow commits</value>
	/// <exception cref="System.IO.IOException">if an error occurred</exception>
	public abstract Set<ObjectId> ShallowCommits { get; }

	internal sealed class AsyncObjectLoaderQueue_1<T> : AsyncObjectLoaderQueue<T> where T : global::NGit.ObjectId {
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

		public T Current => cur;

		public global::NGit.ObjectId ObjectId => cur;

		public ObjectLoader Open() {
			return this.outer_.Open(cur, ObjAny);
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

	/// <summary>Asynchronous object opening.</summary>
	/// <typeparam name="T">type of <c>ObjectId</c></typeparam>
	/// <param name="objectIds">
	/// objects to open from the object store. The supplied collection
	///            must not be modified until the queue has finished.
	/// </param>
	/// <param name="reportMissing">
	/// if true missing objects are reported by calling failure with a
	///            MissingObjectException. This may be more expensive for the
	///            implementation to guarantee. If false the implementation may
	///            choose to report MissingObjectException, or silently skip over
	///            the object with no warning.
	/// </param>
	/// <returns>queue to read the objects from.</returns>
	public virtual AsyncObjectLoaderQueue<T> Open<T>(Iterable<T> objectIds, bool reportMissing) where T : ObjectId {
		Iterator<T> idItr = objectIds.Iterator();
		return new AsyncObjectLoaderQueue_1<T>(this, idItr);
	}

	/// <summary>Get only the size of an object.</summary>
	/// <param name="objectId">identity of the object to open.</param>
	/// <param name="typeHint">
	/// hint about the type of object being requested, e.g.
	///            <see cref="Constants.ObjBlob"/>;
	///            <see cref="ObjectReader.ObjAny"/> if the object type is not known, or does not
	///            matter to the caller.
	/// </param>
	/// <returns>size of object in bytes.</returns>
	/// <exception cref="MissingObjectException">the object does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// typeHint was not OBJ_ANY, and the object's actual type does
	///             not match typeHint.
	/// </exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	/// <remarks>
	/// The default implementation of this method opens an ObjectLoader.
	/// Databases are encouraged to override this if a faster access method is
	/// available to them.
	/// </remarks>
	public virtual long GetObjectSize(AnyObjectId objectId, int typeHint) {
		return Open(objectId, typeHint).Size;
	}

	/// <summary>
	/// Check if the object size is less or equal than certain value
	///
	/// By default, it reads the object from storage to get the size. Subclasses
	/// can implement more efficient lookups.
	/// </summary>
	/// <param name="objectId">identity of the object to open.</param>
	/// <param name="typeHint">
	/// hint about the type of object being requested, e.g.
	///            <see cref="Constants.ObjBlob"/>;
	///            <see cref="ObjectReader.ObjAny"/> if the object type is not known, or does not
	///            matter to the caller.
	/// </param>
	/// <param name="size">threshold value for the size of the object in bytes.</param>
	/// <returns>
	/// true if the object size is equal or smaller than the threshold
	///         value
	/// </returns>
	/// <exception cref="MissingObjectException">the object does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// typeHint was not OBJ_ANY, and the object's actual type does
	///             not match typeHint.
	/// </exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	public virtual bool IsNotLargerThan(AnyObjectId objectId, int typeHint, long size) {
		return Open(objectId, typeHint).Size <= size;
	}

	internal sealed class AsyncObjectSizeQueue_2<T> : AsyncObjectSizeQueue<T> where T : global::NGit.ObjectId {
		internal AsyncObjectSizeQueue_2(ObjectReader outer_, Iterator<T> val_idItr) {
			this.outer_ = outer_;
			this.val_idItr = val_idItr;
		}

		internal T cur;

		internal long sz;

		public bool Next() {
			if (val_idItr.HasNext()) {
				cur = val_idItr.Next();
				sz = outer_.GetObjectSize(cur, ObjAny);
				return true;
			}
			return false;
		}

		public T Current => cur;

		public global::NGit.ObjectId ObjectId => cur;

		public long Size => sz;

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

	/// <summary>Asynchronous object size lookup.</summary>
	/// <typeparam name="T">type of <c>ObjectId</c></typeparam>
	/// <param name="objectIds">
	/// objects to get the size of from the object store. The supplied
	///            collection must not be modified until the queue has finished.
	/// </param>
	/// <param name="reportMissing">
	/// if true missing objects are reported by calling failure with a
	///            MissingObjectException. This may be more expensive for the
	///            implementation to guarantee. If false the implementation may
	///            choose to report MissingObjectException, or silently skip over
	///            the object with no warning.
	/// </param>
	/// <returns>queue to read object sizes from.</returns>
	public virtual AsyncObjectSizeQueue<T> GetObjectSize<T>(Iterable<T> objectIds, bool reportMissing) where T : ObjectId {
		Iterator<T> idItr = objectIds.Iterator();
		return new AsyncObjectSizeQueue_2<T>(this, idItr);
	}

	/// <summary>Advise the reader to avoid unreachable objects.</summary>
	/// <param name="avoid">true to avoid unreachable objects.</param>
	/// <remarks>
	/// While enabled the reader will skip over anything previously proven to be
	/// unreachable. This may be dangerous in the face of concurrent writes.
	/// </remarks>
	public virtual void SetAvoidUnreachableObjects(bool avoid) {
		// Do nothing by default.
	}

	/// <summary>An index that can be used to speed up ObjectWalks.</summary>
	/// <value>the index or null if one does not exist.</value>
	/// <exception cref="System.IO.IOException">when the index fails to load</exception>
	public virtual global::NGit.BitmapIndex BitmapIndex => null;

	/// <summary>Create a reachability checker that will use bitmaps if possible.</summary>
	/// <param name="rw">revwalk for use by the reachability checker</param>
	/// <returns>the most efficient reachability checker for this repository.</returns>
	/// <exception cref="System.IO.IOException">if it cannot open any of the underlying indices.</exception>
	public virtual ReachabilityChecker CreateReachabilityChecker(RevWalk rw) {
		if (BitmapIndex != null) {
			return new BitmappedReachabilityChecker(rw);
		}
		return new PedestrianReachabilityChecker(true, rw);
	}

	/// <summary>
	/// Create an object reachability checker that will use bitmaps if possible.
	///
	/// This reachability checker accepts any object as target. For checks
	/// exclusively between commits, use
	/// <see cref="ObjectReader.CreateReachabilityChecker"/>.
	/// </summary>
	/// <param name="ow">objectwalk for use by the reachability checker</param>
	/// <returns>
	/// the most efficient object reachability checker for this
	///         repository.
	/// </returns>
	/// <exception cref="System.IO.IOException">if it cannot open any of the underlying indices.</exception>
	public virtual ObjectReachabilityChecker CreateObjectReachabilityChecker(ObjectWalk ow) {
		if (BitmapIndex != null) {
			return new BitmappedObjectReachabilityChecker(ow);
		}
		return new PedestrianObjectReachabilityChecker(ow);
	}

	/// <summary>Get the commit-graph for this repository if available.</summary>
	/// <value>
	/// the commit-graph or empty if the commit-graph does not exist or
	///         is invalid; always returns empty when core.commitGraph is false
	///         (default is
	///         <c>org.eclipse.jgit.lib.CoreConfig#DEFAULT_COMMIT_GRAPH_ENABLE</c>).
	/// </value>
	/// <exception cref="System.IO.IOException">if it cannot open any of the underlying commit graph.</exception>
	/// <remarks>
	/// The commit graph can be created/modified/deleted while the repository is
	/// open and specific implementations decide when to refresh it.
	/// </remarks>
	public virtual Optional<global::NGit.Internal.Storage.Commitgraph.CommitGraph> CommitGraph => Optional.Empty<global::NGit.Internal.Storage.Commitgraph.CommitGraph>();

	/// <summary>
	/// Get the <see cref="ObjectInserter"/> from which this
	/// reader was created using <c>inserter.newReader()</c>
	/// </summary>
	/// <value>
	/// the <see cref="ObjectInserter"/> from which this
	///         reader was created using <c>inserter.newReader()</c>, or null if
	///         this reader was not created from an inserter.
	/// </value>
	public virtual ObjectInserter CreatedFromInserter => null;

	/// <summary>Release any resources used by this reader.</summary>
	/// <remarks>
	/// A reader that has been released can be used again, but may need to be
	/// released after the subsequent usage.
	/// </remarks>
	public abstract void Close();

	/// <summary>
	/// Returns the threshold at which a file will be streamed rather than loaded
	/// entirely into memory
	/// </summary>
	/// <value>the threshold in bytes</value>
	public virtual int StreamFileThreshold {
		get {
			return streamFileThreshold;
		}
		set {
			streamFileThreshold = value;
		}
	}

	/// <summary>Wraps a delegate ObjectReader.</summary>
	public abstract class Filter : ObjectReader {
		/// <summary>Get delegate ObjectReader to handle all processing</summary>
		/// <returns>delegate ObjectReader to handle all processing.</returns>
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

		public override Set<ObjectId> ShallowCommits => Delegate().ShallowCommits;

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

		public override global::NGit.BitmapIndex BitmapIndex => Delegate().BitmapIndex;

		public override Optional<global::NGit.Internal.Storage.Commitgraph.CommitGraph> CommitGraph => Delegate().CommitGraph;

		public override ObjectInserter CreatedFromInserter => Delegate().CreatedFromInserter;

		public override void Close() {
			Delegate().Close();
		}
	}
}
