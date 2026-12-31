/*
 * Copyright (C) 2009, 2022 Google Inc. and others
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
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using FileUtils = NGit.Util.FileUtils;
using IO = NGit.Internal.Util.IO;
using JGitText = NGit.Internal.JGitText;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using RepositoryCache = NGit.RepositoryCache;

/// <summary>Traditional file system based <see cref="ObjectDatabase"/>.</summary>
/// <remarks>
/// <para>
/// This is the classical object database representation for a Git repository,
/// where objects are stored loose by hashing them into directories by their
/// <see cref="ObjectId"/>, or are stored in compressed containers
/// known as <see cref="Pack"/>s.
/// </para><para>
/// Optionally an object database can reference one or more alternates; other
/// ObjectDatabase instances that are searched in addition to the current
/// database.
/// </para><para>
/// Databases are divided into two halves: a half that is considered to be fast
/// to search (the <c>PackFile</c>s), and a half that is considered to be slow
/// to search (loose objects). When alternates are present the fast half is fully
/// searched (recursively through all alternates) before the slow half is
/// considered.</para>
/// </remarks>
public class ObjectDirectory : FileObjectDatabase {
	internal interface TriFunctionThrowsException<A, A2, A3, R, E> where E : System.Exception {
		R Apply(A a, A2 a2, A3 a3);
	}

	internal sealed class TriFunctionThrowsExceptionLambda<A, A2, A3, R, E>(System.Func<A, A2, A3, R> body) : TriFunctionThrowsException<A, A2, A3, R, E> where E : System.Exception {
		public R Apply(A a0, A2 a1, A3 a2) {
			return body(a0, a1, a2);
		}
	}

	/// <summary>Maximum number of candidates offered as resolutions of abbreviation.</summary>
	[Sharpen.JavaName("RESOLVE_ABBREV_LIMIT")] private const int ResolveAbbrevLimit = 256;

	private ObjectDirectory.AlternateHandle handle;

	private readonly global::NGit.Config config;

	private readonly File objects;

	private readonly File infoDirectory;

	private readonly LooseObjects loose;

	private readonly global::NGit.Internal.Storage.File.PackDirectory packed;

	private readonly global::NGit.Internal.Storage.File.PackDirectory preserved;

	private readonly File alternatesFile;

	private readonly FileCommitGraph fileCommitGraph;

	private readonly global::NGit.Util.FS fs;

	private readonly AtomicReference<ObjectDirectory.AlternateHandle[]> alternates;

	/// <summary>
	/// Snapshot of the alternates file taken when it was last loaded, or null
	/// if the alternates were given explicitly and must not be refreshed.
	/// </summary>
	private volatile FileSnapshot alternatesSnapshot;

	private readonly File shallowFile;

	private FileSnapshot shallowFileSnapshot = FileSnapshot.Dirty;

	private Set<ObjectId> shallowCommitsIds;

	/// <summary>Initialize a reference to an on-disk object directory.</summary>
	/// <param name="cfg">configuration this directory consults for write settings.</param>
	/// <param name="dir">the location of the <c>objects</c> directory.</param>
	/// <param name="alternatePaths">a list of alternate object directories</param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <param name="shallowFile">
	/// file which contains IDs of shallow commits, null if shallow
	///            commits handling should be turned off
	/// </param>
	/// <exception cref="System.IO.IOException">an alternate object cannot be opened.</exception>
	public ObjectDirectory(global::NGit.Config cfg, File dir, File[] alternatePaths, global::NGit.Util.FS fs, File shallowFile) {
		Init_();
		config = cfg;
		objects = dir;
		infoDirectory = new File(objects, "info");
		//$NON-NLS-1$
		File packDirectory = new File(objects, "pack");
		//$NON-NLS-1$
		File preservedDirectory = new File(packDirectory, "preserved");
		//$NON-NLS-1$
		alternatesFile = new File(objects, Constants.InfoAlternates);
		loose = new LooseObjects(config, objects);
		packed = new global::NGit.Internal.Storage.File.PackDirectory(config, packDirectory);
		preserved = new global::NGit.Internal.Storage.File.PackDirectory(config, preservedDirectory);
		fileCommitGraph = new FileCommitGraph(objects);
		this.fs = fs;
		this.shallowFile = shallowFile;
		alternates = new AtomicReference<ObjectDirectory.AlternateHandle[]>();
		if (alternatePaths != null) {
			ObjectDirectory.AlternateHandle[] alt;
			alt = new ObjectDirectory.AlternateHandle[alternatePaths.Length];
			for (int i = 0; i < alternatePaths.Length; i++) {
				alt[i] = OpenAlternate(alternatePaths[i]);
			}
			alternates.Set(alt);
		}
		else {
			alternatesSnapshot = FileSnapshot.Dirty;
		}
	}

	public sealed override File Directory => loose.Directory;

	/// <summary>Getter for the field <c>packDirectory</c>.</summary>
	/// <value>the location of the <c>pack</c> directory.</value>
	public File PackDirectory => packed.Directory;

	/// <summary>Getter for the field <c>preservedDirectory</c>.</summary>
	/// <value>the location of the <c>preserved</c> directory.</value>
	public File PreservedDirectory => preserved.Directory;

	public override bool Exists() {
		return fs.Exists(objects);
	}

	public override void Create() {
		loose.Create();
		FileUtils.Mkdir(infoDirectory);
		packed.Create();
	}

	public override ObjectDirectoryInserter NewInserter() {
		return new ObjectDirectoryInserter(this, config);
	}

	/// <summary>
	/// Create a new inserter that inserts all objects as pack files, not loose
	/// objects.
	/// </summary>
	/// <returns>new inserter.</returns>
	public virtual PackInserter NewPackInserter() {
		return new PackInserter(this);
	}

	public override void Close() {
		loose.Close();
		packed.Close();
		preserved.Close();
		// Fully close all loaded alternates and clear the alternate list.
		ObjectDirectory.AlternateHandle[] alt = alternates.Get();
		if (alt != null && alternates.CompareAndSet(alt, null)) {
			foreach (ObjectDirectory.AlternateHandle od in alt) {
				od.Close();
			}
		}
	}

	public override Collection<Pack> Packs => packed.Packs;

	public override long ApproximateObjectCount {
		get {
			long count = 0;
			foreach (Pack p in Packs) {
				try {
					count += p.Index.GetObjectCount();
				}
				catch (System.IO.IOException e) {
					return -1;
				}
			}
			return count;
		}
	}

	public override Optional<global::NGit.Internal.Storage.Commitgraph.CommitGraph> CommitGraph {
		get {
			if (config.Get<CoreConfig>(CoreConfig.Key).EnableCommitGraph()) {
				return Optional.OfNullable<global::NGit.Internal.Storage.Commitgraph.CommitGraph>(fileCommitGraph.Get());
			}
			return Optional.Empty<global::NGit.Internal.Storage.Commitgraph.CommitGraph>();
		}
	}

	/// <summary>Add a single existing pack to the list of available pack files.</summary>
	public override Pack OpenPack(File pack) {
		PackFile pf;
		try {
			pf = new PackFile(pack);
		}
		catch (System.ArgumentException e) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().notAValidPack, pack), e);
		}
		string p = pf.GetName();
		// TODO(nasserg): See if PackFile can do these checks instead
		if (p.Length != 50 || !p.StartsWithOrdinal("pack-") || !pf.PackExt.Equals(PackExt.Pack)) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().notAValidPack, pack));
		}
		PackFile bitmapIdx = pf.Create(PackExt.BitmapIndex);
		Pack res = new Pack(config, pack, bitmapIdx.Exists() ? bitmapIdx : null);
		packed.Insert(res);
		return res;
	}

	public override string ToString() {
		return "ObjectDirectory[" + Directory + "]";
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	public override bool Has(AnyObjectId objectId) {
		return loose.HasCached(objectId) || HasPackedOrLooseInSelfOrAlternate(objectId) || (RestoreFromSelfOrAlternate(objectId, null) && HasPackedOrLooseInSelfOrAlternate(objectId));
	}

	private bool HasPackedOrLooseInSelfOrAlternate(AnyObjectId objectId) {
		return HasPackedInSelfOrAlternate(objectId, null) || HasLooseInSelfOrAlternate(objectId, null);
	}

	private bool HasPackedInSelfOrAlternate(AnyObjectId objectId, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		if (HasPackedObject(objectId)) {
			return true;
		}
		skips = AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle alt in MyAlternates()) {
			if (!skips.Contains(alt.GetId())) {
				if (alt.db.HasPackedInSelfOrAlternate(objectId, skips)) {
					return true;
				}
			}
		}
		return false;
	}

	private bool HasLooseInSelfOrAlternate(AnyObjectId objectId, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		if (loose.Has(objectId)) {
			return true;
		}
		skips = AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle alt in MyAlternates()) {
			if (!skips.Contains(alt.GetId())) {
				if (alt.db.HasLooseInSelfOrAlternate(objectId, skips)) {
					return true;
				}
			}
		}
		return false;
	}

	internal virtual bool HasPackedObject(AnyObjectId objectId) {
		return packed.Has(objectId);
	}

	internal override void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id) {
		IO.ThrowIfInterrupted();
		Resolve(matches, id, null);
	}

	private void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		if (!packed.Resolve(matches, id, ResolveAbbrevLimit)) {
			return;
		}
		if (!loose.Resolve(matches, id, ResolveAbbrevLimit)) {
			return;
		}
		skips = AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle alt in MyAlternates()) {
			if (!skips.Contains(alt.GetId())) {
				alt.db.Resolve(matches, id, skips);
				if (matches.Size() > ResolveAbbrevLimit) {
					return;
				}
			}
		}
	}

	internal override ObjectLoader OpenObject(WindowCursor curs, AnyObjectId objectId) {
		IO.ThrowIfInterrupted();
		ObjectLoader ldr = GetFromLocalObjectToPack<ObjectLoader>(curs, objectId, new ObjectDirectory.TriFunctionThrowsExceptionLambda<Pack, WindowCursor, LocalObjectToPack, ObjectLoader, System.IO.IOException>((p, c, l) => p.Load(c, l.offset)));
		if (ldr == null) {
			ldr = OpenObjectWithoutRestoring(curs, objectId);
			if (ldr == null && RestoreFromSelfOrAlternate(objectId, null)) {
				ldr = OpenObjectWithoutRestoring(curs, objectId);
			}
		}
		return ldr;
	}

	private ObjectLoader OpenObjectWithoutRestoring(WindowCursor curs, AnyObjectId objectId) {
		if (loose.HasCached(objectId)) {
			ObjectLoader ldr = OpenLooseObject(curs, objectId);
			if (ldr != null) {
				return ldr;
			}
		}
		ObjectLoader ldr_1 = OpenPackedFromSelfOrAlternate(curs, objectId, null);
		if (ldr_1 != null) {
			return ldr_1;
		}
		return OpenLooseFromSelfOrAlternate(curs, objectId, null);
	}

	private ObjectLoader OpenPackedFromSelfOrAlternate(WindowCursor curs, AnyObjectId objectId, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		ObjectLoader ldr = OpenPackedObject(curs, objectId);
		if (ldr != null) {
			return ldr;
		}
		skips = AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle alt in MyAlternates()) {
			if (!skips.Contains(alt.GetId())) {
				ldr = alt.db.OpenPackedFromSelfOrAlternate(curs, objectId, skips);
				if (ldr != null) {
					return ldr;
				}
			}
		}
		return null;
	}

	private ObjectLoader OpenLooseFromSelfOrAlternate(WindowCursor curs, AnyObjectId objectId, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		ObjectLoader ldr = OpenLooseObject(curs, objectId);
		if (ldr != null) {
			return ldr;
		}
		skips = AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle alt in MyAlternates()) {
			if (!skips.Contains(alt.GetId())) {
				ldr = alt.db.OpenLooseFromSelfOrAlternate(curs, objectId, skips);
				if (ldr != null) {
					return ldr;
				}
			}
		}
		return null;
	}

	internal virtual ObjectLoader OpenPackedObject(WindowCursor curs, AnyObjectId objectId) {
		return packed.Open(curs, objectId);
	}

	internal override ObjectLoader OpenLooseObject(WindowCursor curs, AnyObjectId id) {
		IO.ThrowIfInterrupted();
		return loose.Open(curs, id);
	}

	internal override long GetObjectSize(WindowCursor curs, AnyObjectId id) {
		long? sz = GetFromLocalObjectToPack<long?>(curs, id, new ObjectDirectory.TriFunctionThrowsExceptionLambda<Pack, WindowCursor, LocalObjectToPack, long?, System.IO.IOException>((p, c, l) => p.GetObjectSize(c, l)));
		if (sz == null) {
			sz = GetObjectSizeWithoutRestoring(curs, id);
			if (sz.Value < 0 && RestoreFromSelfOrAlternate(id, null)) {
				sz = GetObjectSizeWithoutRestoring(curs, id);
			}
		}
		return sz.Value;
	}

	private long GetObjectSizeWithoutRestoring(WindowCursor curs, AnyObjectId id) {
		if (loose.HasCached(id)) {
			long len = loose.GetSize(curs, id);
			if (len >= 0) {
				return len;
			}
		}
		long len_1 = GetPackedSizeFromSelfOrAlternate(curs, id, null);
		if (len_1 >= 0) {
			return len_1;
		}
		return GetLooseSizeFromSelfOrAlternate(curs, id, null);
	}

	private long GetPackedSizeFromSelfOrAlternate(WindowCursor curs, AnyObjectId id, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		long len = packed.GetSize(curs, id);
		if (len >= 0) {
			return len;
		}
		skips = AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle alt in MyAlternates()) {
			if (!skips.Contains(alt.GetId())) {
				len = alt.db.GetPackedSizeFromSelfOrAlternate(curs, id, skips);
				if (len >= 0) {
					return len;
				}
			}
		}
		return -1;
	}

	private long GetLooseSizeFromSelfOrAlternate(WindowCursor curs, AnyObjectId id, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		long len = loose.GetSize(curs, id);
		if (len >= 0) {
			return len;
		}
		skips = AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle alt in MyAlternates()) {
			if (!skips.Contains(alt.GetId())) {
				len = alt.db.GetLooseSizeFromSelfOrAlternate(curs, id, skips);
				if (len >= 0) {
					return len;
				}
			}
		}
		return -1;
	}

	private R GetFromLocalObjectToPack<R>(WindowCursor curs, AnyObjectId objectId, ObjectDirectory.TriFunctionThrowsException<Pack, WindowCursor, LocalObjectToPack, R, System.IO.IOException> func) {
		if (objectId is LocalObjectToPack) {
			LocalObjectToPack lotp = (LocalObjectToPack)objectId;
			Pack pack = lotp.pack;
			if (pack != null) {
				try {
					return func.Apply(pack, curs, lotp);
				}
				catch (System.IO.IOException e) {
					// lotp potentially repacked, continue as if lotp not
					// provided
				}
			}
		}
		return default;
	}

	internal override void SelectObjectRepresentation(PackWriter packer, ObjectToPack otp, WindowCursor curs) {
		IO.ThrowIfInterrupted();
		SelectObjectRepresentation(packer, otp, curs, null);
	}

	private void SelectObjectRepresentation(PackWriter packer, ObjectToPack otp, WindowCursor curs, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		packed.SelectRepresentation(packer, otp, curs);
		skips = AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle h in MyAlternates()) {
			if (!skips.Contains(h.GetId())) {
				h.db.SelectObjectRepresentation(packer, otp, curs, skips);
			}
		}
	}

	private bool RestoreFromSelfOrAlternate(AnyObjectId objectId, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		if (RestoreFromSelf(objectId)) {
			return true;
		}
		skips = AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle alt in MyAlternates()) {
			if (!skips.Contains(alt.GetId())) {
				if (alt.db.RestoreFromSelfOrAlternate(objectId, skips)) {
					return true;
				}
			}
		}
		return false;
	}

	private bool RestoreFromSelf(AnyObjectId objectId) {
		Pack preservedPack = preserved.GetPack(objectId);
		if (preservedPack == null) {
			return false;
		}
		PackFile preservedFile = new PackFile(preservedPack.PackFile);
		// Restore the index last since the set will be considered for use once
		// the index appears.
		foreach (PackExt ext in PackExt.Values()) {
			if (!PackExt.Index.Equals(ext)) {
				Restore(preservedFile.Create(ext));
			}
		}
		Restore(preservedFile.Create(PackExt.Index));
		return true;
	}

	private bool Restore(PackFile preservedPack) {
		PackFile restored = preservedPack.CreateForDirectory(packed.Directory);
		try {
			Files.CreateLink(restored.ToPath(), preservedPack.ToPath());
		}
		catch (System.IO.IOException e) {
			return false;
		}
		return true;
	}

	internal override FileObjectDatabase.InsertLooseObjectResult InsertUnpackedObject(File tmp, ObjectId id, bool createDuplicate) {
		// If the object is already in the repository, remove temporary file.
		//
		if (loose.HasCached(id)) {
			FileUtils.Delete(tmp, FileUtils.Retry | FileUtils.SkipMissing);
			return FileObjectDatabase.InsertLooseObjectResult.ExistsLoose;
		}
		if (!createDuplicate && Has(id)) {
			FileUtils.Delete(tmp, FileUtils.Retry | FileUtils.SkipMissing);
			return FileObjectDatabase.InsertLooseObjectResult.ExistsPacked;
		}
		return loose.Insert(tmp, id);
	}

	internal override global::NGit.Config Config => config;

	internal override global::NGit.Util.FS FS => fs;

	public override Set<ObjectId> ShallowCommits {
		get {
			if (shallowFile == null || !shallowFile.IsFile()) {
				return Collections.EmptySet<ObjectId>();
			}
			if (shallowFileSnapshot == null || shallowFileSnapshot.IsModified(shallowFile)) {
				try {
					shallowCommitsIds = FileUtils.ReadWithRetries<HashSet<ObjectId>>(shallowFile, new FileUtils.IOFunctionLambda<File, HashSet<ObjectId>>((f) => {
						FileSnapshot newSnapshot = FileSnapshot.Save(f);
						HashSet<ObjectId> result = new HashSet<ObjectId>();
						using (BufferedReader reader = Open(f))
						{
							string line;
							while ((line = reader.ReadLine()) != null) {
								if (!ObjectId.IsId(line)) {
									throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().badShallowLine, f.GetAbsolutePath(), line));
								}
								result.Add(ObjectId.FromString(line));
							}
						}
						shallowFileSnapshot = newSnapshot;
						return result;
					}));
				}
				catch (System.IO.IOException e) {
					throw e;
				}
				catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().readShallowFailed, shallowFile.GetAbsolutePath()), e);
				}
			}
			return shallowCommitsIds;
		}
		set {
			this.shallowCommitsIds = value;
			LockFile @lock = new LockFile(shallowFile);
			if (!@lock.Lock()) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().lockError, shallowFile.GetAbsolutePath()));
			}
			try {
				if (value.IsEmpty()) {
					if (shallowFile.IsFile()) {
						shallowFile.Delete();
					}
				}
				else {
					try {
						using (OutputStream @out = @lock.GetOutputStream())
						{
							foreach (ObjectId shallowCommit in value) {
								byte[] buf = new byte[Constants.ObjectIdStringLength + 1];
								shallowCommit.CopyTo(buf, 0);
								buf[Constants.ObjectIdStringLength] = unchecked((byte)('\n'));
								@out.Write(buf);
							}
						}
					}
					finally {
						@lock.Commit();
					}
				}
			}
			finally {
				@lock.Unlock();
			}
			if (value.IsEmpty()) {
				shallowFileSnapshot = FileSnapshot.Dirty;
			}
			else {
				shallowFileSnapshot = FileSnapshot.Save(shallowFile);
			}
		}
	}

	internal virtual void CloseAllPackHandles(File packFile) {
		// if the packfile already exists (because we are rewriting a
		// packfile for the same set of objects maybe with different
		// PackConfig) then make sure we get rid of all handles on the file.
		// Windows will not allow for rename otherwise.
		if (packFile.Exists()) {
			foreach (Pack p in packed.Packs) {
				if (packFile.GetPath().Equals(p.PackFile.GetPath())) {
					p.Close();
					break;
				}
			}
		}
	}

	internal virtual ObjectDirectory.AlternateHandle[] MyAlternates() {
		ObjectDirectory.AlternateHandle[] alt = alternates.Get();
		FileSnapshot snap = alternatesSnapshot;
		if (alt != null && (snap == null || !snap.IsModified(alternatesFile))) {
			return alt;
		}
		lock (alternates) {
			alt = alternates.Get();
			snap = alternatesSnapshot;
			if (alt != null && (snap == null || !snap.IsModified(alternatesFile))) {
				return alt;
			}
			ObjectDirectory.AlternateHandle[] old = alt;
			FileSnapshot newSnap = FileSnapshot.Save(alternatesFile);
			try {
				alt = LoadAlternates(old);
			}
			catch (System.IO.IOException e) {
				alt = new ObjectDirectory.AlternateHandle[0];
			}
			alternates.Set(alt);
			alternatesSnapshot = newSnap;
			if (old != null) {
				CloseUnused(old, alt);
			}
		}
		return alt;
	}

	private static void CloseUnused(ObjectDirectory.AlternateHandle[] old, ObjectDirectory.AlternateHandle[] current) {
		foreach (ObjectDirectory.AlternateHandle o in old) {
			bool kept = false;
			foreach (ObjectDirectory.AlternateHandle c in current) {
				if (c == o) {
					kept = true;
					break;
				}
			}
			if (!kept) {
				o.Close();
			}
		}
	}

	internal virtual Set<ObjectDirectory.AlternateHandle.Id> AddMe(Set<ObjectDirectory.AlternateHandle.Id> skips) {
		if (skips == null) {
			skips = new HashSet<ObjectDirectory.AlternateHandle.Id>();
		}
		skips.Add(handle.GetId());
		return skips;
	}

	private ObjectDirectory.AlternateHandle[] LoadAlternates(ObjectDirectory.AlternateHandle[] previous) {
		List<ObjectDirectory.AlternateHandle> l = new ArrayList<ObjectDirectory.AlternateHandle>(4);
		using (BufferedReader br = Open(alternatesFile))
		{
			string line;
			while ((line = br.ReadLine()) != null) {
				File objdir = fs.Resolve(objects, line);
				ObjectDirectory.AlternateHandle reuse = null;
				if (previous != null) {
					foreach (ObjectDirectory.AlternateHandle p in previous) {
						if (p.db.objects.Equals(objdir)) {
							reuse = p;
							break;
						}
					}
				}
				l.Add(reuse != null ? reuse : OpenAlternate(objdir));
			}
		}
		return l.ToArray<ObjectDirectory.AlternateHandle>(new ObjectDirectory.AlternateHandle[0]);
	}

	private static BufferedReader Open(File f) {
		return Files.NewBufferedReader(f.ToPath(), StandardCharsets.UTF_8);
	}

	private ObjectDirectory.AlternateHandle OpenAlternate(File objdir) {
		File parent = objdir.GetParentFile();
		if (Constants.Objects.Equals(objdir.GetName()) && RepositoryCache.FileKey.IsGitRepository(parent, fs)) {
			// If the alternate is a Git repository, reuse a potential existing
			// repository so that the object directory is only monitored and
			// tracked once in the JVM.
			RepositoryCache.FileKey key = RepositoryCache.FileKey.Exact(parent, fs);
			FileRepository db = (FileRepository)RepositoryCache.Open(key);
			return new ObjectDirectory.AlternateRepository(db);
		}
		ObjectDirectory db_1 = new ObjectDirectory(config, objdir, null, fs, null);
		return new ObjectDirectory.AlternateHandle(db_1);
	}

	/// <summary>Compute the location of a loose object file.</summary>
	public override File FileFor(AnyObjectId objectId) {
		return loose.FileFor(objectId);
	}

	internal class AlternateHandle {
		internal class Id {
			internal readonly string alternateId;

			public Id(File @object) {
				string id = null;
				try {
					// resolve symbolic links to their final target:
					id = @object.ToPath().ToRealPath().Normalize().ToString();
				}
				catch (System.Exception ignored) when (!Sharpen.Throwables.IsError(ignored)) {
					// id == null
				}
				this.alternateId = id;
			}

			public override bool Equals(object o) {
				if ((object)o == (object)this) {
					return true;
				}
				if (o == null || !(o is ObjectDirectory.AlternateHandle.Id)) {
					return false;
				}
				ObjectDirectory.AlternateHandle.Id aId = (ObjectDirectory.AlternateHandle.Id)o;
				return Objects.Equals(alternateId, aId.alternateId);
			}

			public override int GetHashCode() {
				if (alternateId == null) {
					return 1;
				}
				return alternateId.GetHashCode();
			}
		}

		internal readonly ObjectDirectory db;

		internal ObjectDirectory.AlternateHandle.Id id;

		internal AlternateHandle(ObjectDirectory db) {
			this.db = db;
		}

		internal virtual void Close() {
			db.Close();
		}

		public virtual ObjectDirectory.AlternateHandle.Id GetId() {
			lock (this) {
				if (id == null) {
					id = new ObjectDirectory.AlternateHandle.Id(db.objects);
				}
				return id;
			}
		}
	}

	internal class AlternateRepository : ObjectDirectory.AlternateHandle {
		internal readonly FileRepository repository;

		internal AlternateRepository(FileRepository r) : base(r.ObjectDatabase) {
			repository = r;
		}

		internal override void Close() {
			repository.Close();
		}
	}

	public override ObjectDatabase NewCachedDatabase() {
		return NewCachedFileObjectDatabase();
	}

	internal virtual CachedObjectDirectory NewCachedFileObjectDatabase() {
		return new CachedObjectDirectory(this);
	}

	internal virtual ObjectDirectory.AlternateHandle.Id AlternateId => handle.GetId();

	internal virtual File InfoDirectory => infoDirectory;

	private void Init_() {
		handle = new ObjectDirectory.AlternateHandle(this);
	}
}
