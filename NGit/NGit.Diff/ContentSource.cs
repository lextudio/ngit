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
using LargeObjectException = NGit.Errors.LargeObjectException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectStream = NGit.ObjectStream;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/*
 * Supplies the content of a file for
 * {@link org.eclipse.jgit.diff.DiffFormatter}.
 * <p>
 * A content source is not thread-safe. Sources may contain state, including
 * information about the last ObjectLoader they returned. Callers must be
 * careful to ensure there is no more than one ObjectLoader pending on any
 * source, at any time.
 */
public abstract class ContentSource {
	/*
	 * Construct a content source for an ObjectReader.
	 *
	 * @param reader
	 *            the reader to obtain blobs from.
	 * @return a source wrapping the reader.
	 */
	public static ContentSource Create(ObjectReader reader) {
		return new ContentSource.ObjectReaderSource(reader);
	}

	/*
	 * Construct a content source for a working directory.
	 *
	 * If the iterator is a {@link org.eclipse.jgit.treewalk.FileTreeIterator}
	 * an optimized version is used that doesn't require seeking through a
	 * TreeWalk.
	 *
	 * @param iterator
	 *            the iterator to obtain source files through.
	 * @return a content source wrapping the iterator.
	 */
	public static ContentSource Create(WorkingTreeIterator iterator) {
		return new ContentSource.WorkingTreeSource(iterator);
	}

	/*
	 * Determine the size of the object.
	 *
	 * @param path
	 *            the path of the file, relative to the root of the repository.
	 * @param id
	 *            blob id of the file, if known.
	 * @return the size in bytes.
	 * @throws java.io.IOException
	 *             the file cannot be accessed.
	 */
	public abstract long Size(string path, ObjectId id);

	/*
	 * Open the object.
	 *
	 * @param path
	 *            the path of the file, relative to the root of the repository.
	 * @param id
	 *            blob id of the file, if known.
	 * @return a loader that can supply the content of the file. The loader must
	 *         be used before another loader can be obtained from this same
	 *         source.
	 * @throws java.io.IOException
	 *             the file cannot be accessed.
	 */
	public abstract ObjectLoader Open(string path, ObjectId id);

	/*
	 * Closes the used resources like ObjectReader, TreeWalk etc. Default
	 * implementation does nothing.
	 *
	 * @since 6.2
	 */
	public virtual void Close() {
		// Do nothing
	}

	/*
	 * Checks if the source is from "working tree", so it can be accessed as a
	 * file directly.
	 *
	 * @since 6.2
	 *
	 * @return true if working tree source and false otherwise (loader must be
	 *         used)
	 */
	public virtual bool IsWorkingTreeSource() {
		return false;
	}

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

		public override bool IsWorkingTreeSource() {
			return false;
		}
	}

	internal class WorkingTreeSource : ContentSource {
		internal readonly TreeWalk tw;

		internal readonly WorkingTreeIterator iterator;

		internal string current;

		internal WorkingTreeIterator ptr;

		internal WorkingTreeSource(WorkingTreeIterator iterator) {
			this.tw = new TreeWalk(iterator.GetRepository(), (ObjectReader)(null));
			this.tw.SetRecursive(true);
			this.iterator = iterator;
		}

		public override long Size(string path, ObjectId id) {
			Seek(path);
			return ptr.GetEntryLength();
		}

		internal sealed class ObjectLoader_1 : ObjectLoader {
			internal ObjectLoader_1(ContentSource.WorkingTreeSource outer_, long val_entrySize) {
				this.outer_ = outer_;
				this.val_entrySize = val_entrySize;
			}

			public override long GetSize() {
				return val_entrySize;
			}

			public override int GetType() {
				return outer_.ptr.GetEntryFileMode().GetObjectType();
			}

			public override ObjectStream OpenStream() {
				long contentLength = val_entrySize;
				InputStream @in = outer_.ptr.OpenEntryStream();
				@in = new BufferedInputStream(@in);
				return new ObjectStream.Filter(GetType(), contentLength, @in);
			}

			public override bool IsLarge() {
				return true;
			}

			public override byte[] GetCachedBytes() {
				throw new LargeObjectException();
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
				tw.SetFilter(PathFilter.Create(path));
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

		public override bool IsWorkingTreeSource() {
			return true;
		}
	}

	/* A pair of sources to access the old and new sides of a DiffEntry. */
	public sealed class Pair {
		internal readonly ContentSource oldSource;

		internal readonly ContentSource newSource;

		/*
		 * Construct a pair of sources.
		 *
		 * @param oldSource
		 *            source to read the old side of a DiffEntry.
		 * @param newSource
		 *            source to read the new side of a DiffEntry.
		 */
		public Pair(ContentSource oldSource, ContentSource newSource) {
			this.oldSource = oldSource;
			this.newSource = newSource;
		}

		/*
		 * Determine the size of the object.
		 *
		 * @param side
		 *            which side of the entry to read (OLD or NEW).
		 * @param ent
		 *            the entry to examine.
		 * @return the size in bytes.
		 * @throws IOException
		 *             the file cannot be accessed.
		 */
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

		/*
		 * Open the object.
		 *
		 * @param side
		 *            which side of the entry to read (OLD or NEW).
		 * @param ent
		 *            the entry to examine.
		 * @return a loader that can supply the content of the file. The loader
		 *         must be used before another loader can be obtained from this
		 *         same source.
		 * @throws IOException
		 *             the file cannot be accessed.
		 */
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

		/*
		 * Closes used resources.
		 *
		 * @since 6.2
		 */
		public void Close() {
			oldSource.Close();
			newSource.Close();
		}

		/*
		 * Checks if source (side) is a "working tree".
		 *
		 * @since 6.2
		 *
		 * @param side
		 *            which side of the entry to read (OLD or NEW).
		 * @return is the source a "working tree"
		 *
		 */
		public bool IsWorkingTreeSource(DiffEntry.Side side) {
			switch (side.Ordinal()) {
			case 0 /* OLD */:
				return oldSource.IsWorkingTreeSource();
			case 1 /* NEW */:
				return newSource.IsWorkingTreeSource();
			default:
				throw new System.ArgumentException();
			}
		}
	}
}
