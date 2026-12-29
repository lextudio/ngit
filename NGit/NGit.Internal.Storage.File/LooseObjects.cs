/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using Config = NGit.Config;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using FileUtils = NGit.Util.FileUtils;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;

/*
 * Traditional file system based loose objects handler.
 * <p>
 * This is the loose object representation for a Git object database, where
 * objects are stored loose by hashing them into directories by their
 * {@link org.eclipse.jgit.lib.ObjectId}.
 */
internal class LooseObjects {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(LooseObjects));

	/*
	 * Maximum number of attempts to read a loose object for which a stale file
	 * handle exception is thrown
	 */
	private const int MAX_STALE_READ_RETRIES = 5;

	private readonly File directory;

	private readonly global::NGit.Internal.Storage.File.UnpackedObjectCache unpackedObjectCache;

	private readonly CoreConfig.TrustStat trustLooseObjectStat;

	/*
	 * Initialize a reference to an on-disk object directory.
	 *
	 * @param config
	 *            configuration for the loose objects handler.
	 * @param dir
	 *            the location of the <code>objects</code> directory.
	 */
	internal LooseObjects(Config config, File dir) {
		directory = dir;
		unpackedObjectCache = new global::NGit.Internal.Storage.File.UnpackedObjectCache();
		trustLooseObjectStat = config.Get<CoreConfig>(CoreConfig.KEY).GetTrustLooseObjectStat();
	}

	/*
	 * Getter for the field <code>directory</code>.
	 *
	 * @return the location of the <code>objects</code> directory.
	 */
	internal virtual File GetDirectory() {
		return directory;
	}

	internal virtual void Create() {
		FileUtils.Mkdirs(directory);
	}

	internal virtual void Close() {
		UnpackedObjectCache().Clear();
	}

	public override string ToString() {
		return "LooseObjects[" + directory + "]";
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	internal virtual bool HasCached(AnyObjectId id) {
		return UnpackedObjectCache().IsUnpacked(id);
	}

	/*
	 * Does the requested object exist as a loose object?
	 *
	 * @param objectId
	 *            identity of the object to test for existence of.
	 * @return {@code true} if the specified object is stored as a loose object.
	 */
	internal virtual bool Has(AnyObjectId objectId) {
		bool exists = HasWithoutRefresh(objectId);
		if (trustLooseObjectStat == CoreConfig.TrustStat.ALWAYS || exists) {
			return exists;
		}
		try {
			using (InputStream _ = Files.NewInputStream(directory.ToPath()))
			{
				// refresh directory to work around NFS caching issue
			}
		}
		catch (System.IO.IOException e) {
			return false;
		}
		return HasWithoutRefresh(objectId);
	}

	private bool HasWithoutRefresh(AnyObjectId objectId) {
		return FileFor(objectId).Exists();
	}

	/*
	 * Find objects matching the prefix abbreviation.
	 *
	 * @param matches
	 *            set to add any located ObjectIds to. This is an output
	 *            parameter.
	 * @param id
	 *            prefix to search for.
	 * @param matchLimit
	 *            maximum number of results to return. At most this many
	 *            ObjectIds should be added to matches before returning.
	 * @return {@code true} if the matches were exhausted before reaching
	 *         {@code maxLimit}.
	 */
	internal virtual bool Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		string fanOut = id.Name().SubstringTo(0, 2);
		string[] entries = (new File(directory, fanOut)).List();
		if (entries != null) {
			foreach (string e in entries) {
				if (e.Length != Constants.OBJECT_ID_STRING_LENGTH - 2) {
					continue;
				}
				try {
					ObjectId entId = ObjectId.FromString(fanOut + e);
					if (id.PrefixCompare(entId) == 0) {
						matches.Add(entId);
					}
				}
				catch (System.ArgumentException notId) {
					continue;
				}
				if (matches.Size() > matchLimit) {
					return false;
				}
			}
		}
		return true;
	}

	internal virtual ObjectLoader Open(WindowCursor curs, AnyObjectId id) {
		File path = FileFor(id);
		for (int retries = 0; retries < MAX_STALE_READ_RETRIES; retries++) {
			bool reload = true;
			switch (trustLooseObjectStat.Ordinal()) {
			case 0 /* NEVER */:
				break;
			case 2 /* AFTER_OPEN */:
				try {
					using (InputStream _ = Files.NewInputStream(path.GetParentFile().ToPath()))
					{
						// open the loose object's fanout directory to refresh
						// attributes (on some NFS clients)
					}
				}
				catch (System.IO.IOException ignored) {
					// best effort, opening a directory fails on some
					// platforms, e.g. Windows
				}
				goto case 1 /* ALWAYS */;
			//$FALL-THROUGH$
			case 1 /* ALWAYS */:
				if (!path.Exists()) {
					reload = false;
				}
				break;
			case 3 /* INHERIT */:
				// only used in CoreConfig internally
				throw new System.InvalidOperationException();
			}
			if (reload) {
				try {
					return GetObjectLoader(curs, path, id);
				}
				catch (System.IO.FileNotFoundException noFile) {
					if (path.Exists()) {
						throw noFile;
					}
					break;
				}
				catch (System.IO.IOException e) {
					if (!FileUtils.IsStaleFileHandleInCausalChain(e)) {
						throw e;
					}
					if (LOG.IsDebugEnabled()) {
						LOG.Debug(MessageFormat.Format(JGitText.Get().looseObjectHandleIsStale, id.Name(), Integer.ValueOf(retries), Integer.ValueOf(MAX_STALE_READ_RETRIES)));
					}
				}
			}
		}
		UnpackedObjectCache().Remove(id);
		return null;
	}

	/*
	 * Provides a loader for an objectId
	 *
	 * @param curs
	 *            cursor on the database
	 * @param path
	 *            the path of the loose object
	 * @param id
	 *            the object id
	 * @return a loader for the loose file object
	 * @throws IOException
	 *             when file does not exist or it could not be opened
	 */
	internal virtual ObjectLoader GetObjectLoader(WindowCursor curs, File path, AnyObjectId id) {
		try {
			return GetObjectLoaderWithoutRefresh(curs, path, id);
		}
		catch (System.IO.FileNotFoundException e) {
			if (trustLooseObjectStat == CoreConfig.TrustStat.ALWAYS) {
				throw e;
			}
			try {
				using (InputStream _ = Files.NewInputStream(directory.ToPath()))
				{
					// refresh directory to work around NFS caching issues
				}
			}
			catch (System.IO.IOException ignored) {
				// best effort, opening a directory fails on some platforms,
				// e.g. Windows
			}
			return GetObjectLoaderWithoutRefresh(curs, path, id);
		}
	}

	private ObjectLoader GetObjectLoaderWithoutRefresh(WindowCursor curs, File path, AnyObjectId id) {
		using (FileInputStream @in = new FileInputStream(path))
		{
			UnpackedObjectCache().Add(id);
			return UnpackedObject.Open(@in, path, id, curs);
		}
	}

	/*
	 * <p>
	 * Getter for the field <code>unpackedObjectCache</code>.
	 * </p>
	 * This accessor is particularly useful to allow mocking of this class for
	 * testing purposes.
	 *
	 * @return the cache of the objects currently unpacked.
	 */
	internal virtual global::NGit.Internal.Storage.File.UnpackedObjectCache UnpackedObjectCache() {
		return unpackedObjectCache;
	}

	internal virtual long GetSize(WindowCursor curs, AnyObjectId id) {
		try {
			return GetSizeWithoutRefresh(curs, id);
		}
		catch (System.IO.FileNotFoundException noFile) {
			try {
				if (trustLooseObjectStat == CoreConfig.TrustStat.ALWAYS) {
					throw noFile;
				}
				try {
					using (InputStream _ = Files.NewInputStream(directory.ToPath()))
					{
						// refresh directory to work around NFS caching issue
					}
				}
				catch (System.IO.IOException ignored) {
					// best effort, opening a directory fails on some
					// platforms, e.g. Windows
				}
				return GetSizeWithoutRefresh(curs, id);
			}
			catch (System.IO.FileNotFoundException unused) {
				if (FileFor(id).Exists()) {
					throw noFile;
				}
				UnpackedObjectCache().Remove(id);
				return -1;
			}
		}
	}

	private long GetSizeWithoutRefresh(WindowCursor curs, AnyObjectId id) {
		File f = FileFor(id);
		using (FileInputStream @in = new FileInputStream(f))
		{
			UnpackedObjectCache().Add(id);
			return UnpackedObject.GetSize(@in, id, curs);
		}
	}

	internal virtual FileObjectDatabase.InsertLooseObjectResult Insert(File tmp, ObjectId id) {
		File dst = FileFor(id);
		if (dst.Exists()) {
			// We want to be extra careful and avoid replacing an object
			// that already exists. We can't be sure renameTo() would
			// fail on all platforms if dst exists, so we check first.
			//
			FileUtils.Delete(tmp, FileUtils.RETRY | FileUtils.SKIP_MISSING);
			return FileObjectDatabase.InsertLooseObjectResult.EXISTS_LOOSE;
		}
		try {
			return TryMove(tmp, dst, id);
		}
		catch (NoSuchFileException e) {
			// It's possible the directory doesn't exist yet as the object
			// directories are always lazily created. Note that we try the
			// rename/move first as the directory likely does exist.
			//
			// Create the directory.
			//
			FileUtils.Mkdir(dst.GetParentFile(), true);
		}
		catch (System.IO.IOException e) {
			// Any other IO error is considered a failure.
			//
			LOG.Error(e.Message, e);
			FileUtils.Delete(tmp, FileUtils.RETRY | FileUtils.SKIP_MISSING);
			return FileObjectDatabase.InsertLooseObjectResult.FAILURE;
		}
		try {
			return TryMove(tmp, dst, id);
		}
		catch (System.IO.IOException e) {
			// The object failed to be renamed into its proper location and
			// it doesn't exist in the repository either. We really don't
			// know what went wrong, so fail.
			//
			LOG.Error(e.Message, e);
			FileUtils.Delete(tmp, FileUtils.RETRY | FileUtils.SKIP_MISSING);
			return FileObjectDatabase.InsertLooseObjectResult.FAILURE;
		}
	}

	private FileObjectDatabase.InsertLooseObjectResult TryMove(File tmp, File dst, ObjectId id) {
		Files.Move(FileUtils.ToPath(tmp), FileUtils.ToPath(dst), StandardCopyOption.ATOMIC_MOVE);
		dst.SetReadOnly();
		UnpackedObjectCache().Add(id);
		return FileObjectDatabase.InsertLooseObjectResult.INSERTED;
	}

	/*
	 * Compute the location of a loose object file.
	 *
	 * @param objectId
	 *            identity of the object to get the File location for.
	 * @return {@link java.io.File} location of the specified loose object.
	 */
	internal virtual File FileFor(AnyObjectId objectId) {
		string n = objectId.Name();
		string d = n.SubstringTo(0, 2);
		string f = n.Substring(2);
		return new File(new File(GetDirectory(), d), f);
	}
}
