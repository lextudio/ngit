/*
 * Copyright (C) 2010, 2021 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using Constants = NGit.Constants;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using LargeObjectException = NGit.Errors.LargeObjectException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectStream = NGit.ObjectStream;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/// <summary>
/// Supplies the content of a file for
/// <see cref="DiffFormatter"/>.
/// </summary>
/// <remarks>
/// A content source is not thread-safe. Sources may contain state, including
/// information about the last ObjectLoader they returned. Callers must be
/// careful to ensure there is no more than one ObjectLoader pending on any
/// source, at any time.
/// </remarks>
public abstract class ContentSource {
	/// <summary>Construct a content source for an ObjectReader.</summary>
	/// <param name="reader">the reader to obtain blobs from.</param>
	/// <returns>a source wrapping the reader.</returns>
	public static ContentSource Create(ObjectReader reader) {
		return new ContentSource.ObjectReaderSource(reader);
	}

	/// <summary>
	/// Construct a content source for a working directory.
	///
	/// If the iterator is a <see cref="FileTreeIterator"/>
	/// an optimized version is used that doesn't require seeking through a
	/// TreeWalk.
	/// </summary>
	/// <param name="iterator">the iterator to obtain source files through.</param>
	/// <returns>a content source wrapping the iterator.</returns>
	public static ContentSource Create(WorkingTreeIterator iterator) {
		return new ContentSource.WorkingTreeSource(iterator);
	}

	/// <summary>Determine the size of the object.</summary>
	/// <param name="path">the path of the file, relative to the root of the repository.</param>
	/// <param name="id">blob id of the file, if known.</param>
	/// <returns>the size in bytes.</returns>
	/// <exception cref="System.IO.IOException">the file cannot be accessed.</exception>
	public abstract long Size(string path, ObjectId id);

	/// <summary>Open the object.</summary>
	/// <param name="path">the path of the file, relative to the root of the repository.</param>
	/// <param name="id">blob id of the file, if known.</param>
	/// <returns>
	/// a loader that can supply the content of the file. The loader must
	///         be used before another loader can be obtained from this same
	///         source.
	/// </returns>
	/// <exception cref="System.IO.IOException">the file cannot be accessed.</exception>
	public abstract ObjectLoader Open(string path, ObjectId id);

	/// <summary>
	/// Closes the used resources like ObjectReader, TreeWalk etc. Default
	/// implementation does nothing.
	/// </summary>
	public virtual void Close() {
		// Do nothing
	}

	/// <summary>
	/// Checks if the source is from "working tree", so it can be accessed as a
	/// file directly.
	/// </summary>
	/// <value>
	/// true if working tree source and false otherwise (loader must be
	///         used)
	/// </value>
	public virtual bool IsWorkingTreeSource => false;

	internal class ObjectReaderSource : ContentSource {
		internal readonly ObjectReader reader;

		internal ObjectReaderSource(ObjectReader reader) {
			this.reader = reader;
		}

		public override long Size(string path, ObjectId id) {
			try {
				return reader.GetObjectSize(id, Constants.OBJ_BLOB);
			}
			catch (MissingObjectException ignore) {
				return 0;
			}
		}

		public override ObjectLoader Open(string path, ObjectId id) {
			return reader.Open(id, Constants.OBJ_BLOB);
		}

		public override void Close() {
			reader.Close();
		}

		public override bool IsWorkingTreeSource => false;
	}

	internal class WorkingTreeSource : ContentSource {
		internal readonly TreeWalk tw;

		internal readonly WorkingTreeIterator iterator;

		internal string current;

		internal WorkingTreeIterator ptr;

		internal WorkingTreeSource(WorkingTreeIterator iterator) {
			this.tw = new TreeWalk(iterator.Repository, (ObjectReader)(null));
			this.tw.IsRecursive = true;
			this.iterator = iterator;
		}

		public override long Size(string path, ObjectId id) {
			Seek(path);
			return ptr.EntryLength;
		}

		internal sealed class ObjectLoader_1 : ObjectLoader {
			internal ObjectLoader_1(ContentSource.WorkingTreeSource outer_, long val_entrySize) {
				this.outer_ = outer_;
				this.val_entrySize = val_entrySize;
			}

			public override long Size => val_entrySize;

			public override int Type => outer_.ptr.EntryFileMode.ObjectType;

			public override ObjectStream OpenStream() {
				long contentLength = val_entrySize;
				InputStream @in = outer_.ptr.OpenEntryStream();
				@in = new BufferedInputStream(@in);
				return new ObjectStream.Filter(Type, contentLength, @in);
			}

			public override bool IsLarge => true;

			public override byte[] CachedBytes {
				get {
					throw new LargeObjectException();
				}
			}

			internal readonly long val_entrySize;

			internal readonly ContentSource.WorkingTreeSource outer_;
		}

		public override ObjectLoader Open(string path, ObjectId id) {
			Seek(path);
			long entrySize = ptr.GetEntryContentLength();
			return new ObjectLoader_1(this, entrySize);
		}

		internal void Seek(string path) {
			if (!path.Equals(current)) {
				iterator.Reset();
				// Possibly this iterator had an associated DirCacheIterator,
				// but we have no access to it and thus don't know about it.
				// We have to reset this iterator here to work without
				// DirCacheIterator and to descend always into ignored
				// directories. Otherwise we might not find tracked files below
				// ignored folders. Since we're looking only for a single
				// specific path this is not a performance problem.
				iterator.SetWalkIgnoredDirectories(true);
				iterator.SetDirCacheIterator(null, -1);
				tw.Reset();
				tw.AddTree(iterator);
				tw.Filter = PathFilter.Create(path);
				current = path;
				if (!tw.Next()) {
					throw new System.IO.FileNotFoundException(path);
				}
				ptr = tw.GetTree<WorkingTreeIterator>(0, typeof(WorkingTreeIterator));
				if (ptr == null) {
					throw new System.IO.FileNotFoundException(path);
				}
			}
		}

		public override void Close() {
			tw.Close();
		}

		public override bool IsWorkingTreeSource => true;
	}

	/// <summary>A pair of sources to access the old and new sides of a DiffEntry.</summary>
	public sealed class Pair {
		internal readonly ContentSource oldSource;

		internal readonly ContentSource newSource;

		/// <summary>Construct a pair of sources.</summary>
		/// <param name="oldSource">source to read the old side of a DiffEntry.</param>
		/// <param name="newSource">source to read the new side of a DiffEntry.</param>
		public Pair(ContentSource oldSource, ContentSource newSource) {
			this.oldSource = oldSource;
			this.newSource = newSource;
		}

		/// <summary>Determine the size of the object.</summary>
		/// <param name="side">which side of the entry to read (OLD or NEW).</param>
		/// <param name="ent">the entry to examine.</param>
		/// <returns>the size in bytes.</returns>
		/// <exception cref="System.IO.IOException">the file cannot be accessed.</exception>
		public long Size(DiffEntry.Side side, DiffEntry ent) {
			switch (side.Ordinal()) {
			case 0 /* OLD */:
				return oldSource.Size(ent.oldPath, ent.oldId.ToObjectId());
			case 1 /* NEW */:
				return newSource.Size(ent.newPath, ent.newId.ToObjectId());
			default:
				throw new System.ArgumentException();
			}
		}

		/// <summary>Open the object.</summary>
		/// <param name="side">which side of the entry to read (OLD or NEW).</param>
		/// <param name="ent">the entry to examine.</param>
		/// <returns>
		/// a loader that can supply the content of the file. The loader
		///         must be used before another loader can be obtained from this
		///         same source.
		/// </returns>
		/// <exception cref="System.IO.IOException">the file cannot be accessed.</exception>
		public ObjectLoader Open(DiffEntry.Side side, DiffEntry ent) {
			switch (side.Ordinal()) {
			case 0 /* OLD */:
				return oldSource.Open(ent.oldPath, ent.oldId.ToObjectId());
			case 1 /* NEW */:
				return newSource.Open(ent.newPath, ent.newId.ToObjectId());
			default:
				throw new System.ArgumentException();
			}
		}

		/// <summary>Closes used resources.</summary>
		public void Close() {
			oldSource.Close();
			newSource.Close();
		}

		/// <summary>Checks if source (side) is a "working tree".</summary>
		/// <param name="side">which side of the entry to read (OLD or NEW).</param>
		/// <returns>is the source a "working tree"</returns>
		public bool IsWorkingTreeSource(DiffEntry.Side side) {
			switch (side.Ordinal()) {
			case 0 /* OLD */:
				return oldSource.IsWorkingTreeSource;
			case 1 /* NEW */:
				return newSource.IsWorkingTreeSource;
			default:
				throw new System.ArgumentException();
			}
		}
	}
}
