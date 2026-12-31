/*
 * Copyright (C) 2010, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2010, 2022 JetBrains s.r.o. and others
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
using ICommitGraph = NGit.Internal.Storage.Commitgraph.ICommitGraph;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;

/// <summary>The cached instance of an <see cref="ObjectDirectory"/>.</summary>
/// <remarks>
/// This class caches the list of loose objects in memory, so the file system is
/// not queried with stat calls.
/// </remarks>
internal class CachedObjectDirectory : FileObjectDatabase {
	/// <summary>
	/// The set that contains unpacked objects identifiers, it is created when
	/// the cached instance is created.
	/// </summary>
	private global::NGit.ObjectIdOwnerMap<CachedObjectDirectory.UnpackedObjectId> unpackedObjects;

	private readonly ObjectDirectory wrapped;

	private CachedObjectDirectory[] alts;

	/// <summary>The constructor</summary>
	/// <param name="wrapped">the wrapped database</param>
	internal CachedObjectDirectory(ObjectDirectory wrapped) {
		this.wrapped = wrapped;
		this.unpackedObjects = ScanLoose();
	}

	private global::NGit.ObjectIdOwnerMap<CachedObjectDirectory.UnpackedObjectId> ScanLoose() {
		global::NGit.ObjectIdOwnerMap<CachedObjectDirectory.UnpackedObjectId> m = new global::NGit.ObjectIdOwnerMap<CachedObjectDirectory.UnpackedObjectId>();
		File objects = wrapped.Directory;
		string[] fanout = objects.List();
		if (fanout == null) {
			return m;
		}
		foreach (string d in fanout) {
			if (d.Length != 2) {
				continue;
			}
			string[] entries = (new File(objects, d)).List();
			if (entries == null) {
				continue;
			}
			foreach (string e in entries) {
				if (e.Length != Constants.ObjectIdStringLength - 2) {
					continue;
				}
				try {
					ObjectId id = ObjectId.FromString(d + e);
					m.Add<CachedObjectDirectory.UnpackedObjectId>(new CachedObjectDirectory.UnpackedObjectId(id));
				}
				catch (System.ArgumentException notAnObject) {
					// ignoring the file that does not represent loose object
				}
			}
		}
		return m;
	}

	public override void Close() {
		// Don't close anything.
	}

	public override ObjectDatabase NewCachedDatabase() {
		return this;
	}

	public override File Directory => wrapped.Directory;

	public override File FileFor(AnyObjectId id) {
		return wrapped.FileFor(id);
	}

	internal override global::NGit.Config Config => wrapped.Config;

	internal override global::NGit.Util.FS FS => wrapped.FS;

	public override Set<ObjectId> ShallowCommits {
		get {
			return wrapped.ShallowCommits;
		}
		set {
			wrapped.ShallowCommits = value;
		}
	}

	private CachedObjectDirectory[] MyAlternates() {
		if (alts == null) {
			ObjectDirectory.AlternateHandle[] src = wrapped.MyAlternates();
			alts = new CachedObjectDirectory[src.Length];
			for (int i = 0; i < alts.Length; i++) {
				alts[i] = src[i].db.NewCachedFileObjectDatabase();
			}
		}
		return alts;
	}

	private Set<ObjectDirectory.AlternateHandle.Id> SkipMe(Set<ObjectDirectory.AlternateHandle.Id> skips) {
		Set<ObjectDirectory.AlternateHandle.Id> withMe = new HashSet<ObjectDirectory.AlternateHandle.Id>();
		if (skips != null) {
			withMe.AddAll(skips);
		}
		withMe.Add(AlternateId);
		return withMe;
	}

	internal override void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id) {
		wrapped.Resolve(matches, id);
	}

	public override bool Has(AnyObjectId objectId) {
		return Has(objectId, null);
	}

	private bool Has(AnyObjectId objectId, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		if (unpackedObjects.Contains(objectId)) {
			return true;
		}
		if (wrapped.HasPackedObject(objectId)) {
			return true;
		}
		skips = SkipMe(skips);
		foreach (CachedObjectDirectory alt in MyAlternates()) {
			if (!skips.Contains(alt.AlternateId)) {
				if (alt.Has(objectId, skips)) {
					return true;
				}
			}
		}
		return false;
	}

	internal override ObjectLoader OpenObject(WindowCursor curs, AnyObjectId objectId) {
		return OpenObject(curs, objectId, null);
	}

	private ObjectLoader OpenObject(WindowCursor curs, AnyObjectId objectId, Set<ObjectDirectory.AlternateHandle.Id> skips) {
		ObjectLoader ldr = OpenLooseObject(curs, objectId);
		if (ldr != null) {
			return ldr;
		}
		ldr = wrapped.OpenPackedObject(curs, objectId);
		if (ldr != null) {
			return ldr;
		}
		skips = SkipMe(skips);
		foreach (CachedObjectDirectory alt in MyAlternates()) {
			if (!skips.Contains(alt.AlternateId)) {
				ldr = alt.OpenObject(curs, objectId, skips);
				if (ldr != null) {
					return ldr;
				}
			}
		}
		return null;
	}

	internal override long GetObjectSize(WindowCursor curs, AnyObjectId objectId) {
		// Object size is unlikely to be requested from contexts using
		// this type. Don't bother trying to accelerate the lookup.
		return wrapped.GetObjectSize(curs, objectId);
	}

	internal override ObjectLoader OpenLooseObject(WindowCursor curs, AnyObjectId id) {
		if (unpackedObjects.Contains(id)) {
			ObjectLoader ldr = wrapped.OpenLooseObject(curs, id);
			if (ldr != null) {
				return ldr;
			}
			unpackedObjects = ScanLoose();
		}
		return null;
	}

	internal override FileObjectDatabase.InsertLooseObjectResult InsertUnpackedObject(File tmp, ObjectId objectId, bool createDuplicate) {
		FileObjectDatabase.InsertLooseObjectResult result = wrapped.InsertUnpackedObject(tmp, objectId, createDuplicate);
		switch (result.Ordinal()) {
		case 0 /* INSERTED */:
		case 2 /* EXISTS_LOOSE */:
			unpackedObjects.AddIfAbsent<CachedObjectDirectory.UnpackedObjectId>(new CachedObjectDirectory.UnpackedObjectId(objectId));
			break;
		case 1 /* EXISTS_PACKED */:
		case 3 /* FAILURE */:
			break;
		}
		return result;
	}

	public override Pack OpenPack(File pack) {
		return wrapped.OpenPack(pack);
	}

	internal override void SelectObjectRepresentation(PackWriter packer, ObjectToPack otp, WindowCursor curs) {
		wrapped.SelectObjectRepresentation(packer, otp, curs);
	}

	public override Collection<Pack> Packs => wrapped.Packs;

	public override Optional<ICommitGraph> CommitGraph => wrapped.CommitGraph;

	internal class UnpackedObjectId : global::NGit.ObjectIdOwnerMap.Entry {
		internal UnpackedObjectId(AnyObjectId id) : base(id) {
		}
	}

	private ObjectDirectory.AlternateHandle.Id AlternateId => wrapped.AlternateId;

	public override long ApproximateObjectCount {
		get {
			long count = 0;
			foreach (Pack p in Packs) {
				try {
					count += p.ObjectCount;
				}
				catch (System.IO.IOException e) {
					return -1;
				}
			}
			return count;
		}
	}
}
