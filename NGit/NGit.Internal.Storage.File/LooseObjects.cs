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

/// <summary>Traditional file system based loose objects handler.</summary>
/// <remarks>
/// This is the loose object representation for a Git object database, where
/// objects are stored loose by hashing them into directories by their
/// <see cref="ObjectId"/>.
/// </remarks>
internal class LooseObjects {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(LooseObjects));

	/// <summary>
	/// Maximum number of attempts to read a loose object for which a stale file
	/// handle exception is thrown
	/// </summary>
	[Sharpen.JavaName("MAX_STALE_READ_RETRIES")] private const int MaxStaleReadRetries = 5;

	private readonly File directory;

	private readonly global::NGit.Internal.Storage.File.UnpackedObjectCache unpackedObjectCache;

	private readonly CoreConfig.TrustStat trustLooseObjectStat;

	/// <summary>Initialize a reference to an on-disk object directory.</summary>
	/// <param name="config">configuration for the loose objects handler.</param>
	/// <param name="dir">the location of the <c>objects</c> directory.</param>
	internal LooseObjects(Config config, File dir) {
		directory = dir;
		unpackedObjectCache = new global::NGit.Internal.Storage.File.UnpackedObjectCache();
		trustLooseObjectStat = config.Get<CoreConfig>(CoreConfig.Key).TrustLooseObjectStat;
	}

	/// <summary>Getter for the field <c>directory</c>.</summary>
	/// <value>the location of the <c>objects</c> directory.</value>
	internal virtual File Directory => directory;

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

	/// <summary>Does the requested object exist as a loose object?</summary>
	/// <param name="objectId">identity of the object to test for existence of.</param>
	/// <returns><c>true</c> if the specified object is stored as a loose object.</returns>
	internal virtual bool Has(AnyObjectId objectId) {
		bool exists = HasWithoutRefresh(objectId);
		if (trustLooseObjectStat == CoreConfig.TrustStat.Always || exists) {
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

	/// <summary>Find objects matching the prefix abbreviation.</summary>
	/// <param name="matches">
	/// set to add any located ObjectIds to. This is an output
	///            parameter.
	/// </param>
	/// <param name="id">prefix to search for.</param>
	/// <param name="matchLimit">
	/// maximum number of results to return. At most this many
	///            ObjectIds should be added to matches before returning.
	/// </param>
	/// <returns>
	/// <c>true</c> if the matches were exhausted before reaching
	///         <c>maxLimit</c>.
	/// </returns>
	internal virtual bool Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		string fanOut = id.Name().SubstringTo(0, 2);
		string[] entries = (new File(directory, fanOut)).List();
		if (entries != null) {
			foreach (string e in entries) {
				if (e.Length != Constants.ObjectIdStringLength - 2) {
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
		for (int retries = 0; retries < MaxStaleReadRetries; retries++) {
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
					if (Log.IsDebugEnabled()) {
						Log.Debug(MessageFormat.Format(JGitText.Get().looseObjectHandleIsStale, id.Name(), Integer.ValueOf(retries), Integer.ValueOf(MaxStaleReadRetries)));
					}
				}
			}
		}
		UnpackedObjectCache().Remove(id);
		return null;
	}

	/// <summary>Provides a loader for an objectId</summary>
	/// <param name="curs">cursor on the database</param>
	/// <param name="path">the path of the loose object</param>
	/// <param name="id">the object id</param>
	/// <returns>a loader for the loose file object</returns>
	/// <exception cref="System.IO.IOException">when file does not exist or it could not be opened</exception>
	internal virtual ObjectLoader GetObjectLoader(WindowCursor curs, File path, AnyObjectId id) {
		try {
			return GetObjectLoaderWithoutRefresh(curs, path, id);
		}
		catch (System.IO.FileNotFoundException e) {
			if (trustLooseObjectStat == CoreConfig.TrustStat.Always) {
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

	/// <summary>
	/// <para>
	/// Getter for the field <c>unpackedObjectCache</c>.
	/// </para>
	/// This accessor is particularly useful to allow mocking of this class for
	/// testing purposes.
	/// </summary>
	/// <returns>the cache of the objects currently unpacked.</returns>
	internal virtual global::NGit.Internal.Storage.File.UnpackedObjectCache UnpackedObjectCache() {
		return unpackedObjectCache;
	}

	internal virtual long GetSize(WindowCursor curs, AnyObjectId id) {
		try {
			return GetSizeWithoutRefresh(curs, id);
		}
		catch (System.IO.FileNotFoundException noFile) {
			try {
				if (trustLooseObjectStat == CoreConfig.TrustStat.Always) {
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
			FileUtils.Delete(tmp, FileUtils.Retry | FileUtils.SkipMissing);
			return FileObjectDatabase.InsertLooseObjectResult.ExistsLoose;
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
			Log.Error(e.Message, e);
			FileUtils.Delete(tmp, FileUtils.Retry | FileUtils.SkipMissing);
			return FileObjectDatabase.InsertLooseObjectResult.Failure;
		}
		try {
			return TryMove(tmp, dst, id);
		}
		catch (System.IO.IOException e) {
			// The object failed to be renamed into its proper location and
			// it doesn't exist in the repository either. We really don't
			// know what went wrong, so fail.
			//
			Log.Error(e.Message, e);
			FileUtils.Delete(tmp, FileUtils.Retry | FileUtils.SkipMissing);
			return FileObjectDatabase.InsertLooseObjectResult.Failure;
		}
	}

	private FileObjectDatabase.InsertLooseObjectResult TryMove(File tmp, File dst, ObjectId id) {
		Files.Move(FileUtils.ToPath(tmp), FileUtils.ToPath(dst), StandardCopyOption.ATOMIC_MOVE);
		dst.SetReadOnly();
		UnpackedObjectCache().Add(id);
		return FileObjectDatabase.InsertLooseObjectResult.Inserted;
	}

	/// <summary>Compute the location of a loose object file.</summary>
	/// <param name="objectId">identity of the object to get the File location for.</param>
	/// <returns><c>java.io.File</c> location of the specified loose object.</returns>
	internal virtual File FileFor(AnyObjectId objectId) {
		string n = objectId.Name();
		string d = n.SubstringTo(0, 2);
		string f = n.Substring(2);
		return new File(new File(Directory, d), f);
	}
}
