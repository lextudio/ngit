/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using IObjectIdSet = NGit.IObjectIdSet;
using MutableObjectId = NGit.MutableObjectId;

/// <summary>Lazily loads a set of ObjectIds, one per line.</summary>
public class LazyObjectIdSetFile : IObjectIdSet {
	private readonly File src;

	private global::NGit.ObjectIdOwnerMap<LazyObjectIdSetFile.Entry> set;

	/// <summary>Create a new lazy set from a file.</summary>
	/// <param name="src">the source file.</param>
	public LazyObjectIdSetFile(File src) {
		this.src = src;
	}

	public virtual bool Contains(AnyObjectId objectId) {
		if (set == null) {
			set = Load();
		}
		return set.Contains(objectId);
	}

	private global::NGit.ObjectIdOwnerMap<LazyObjectIdSetFile.Entry> Load() {
		global::NGit.ObjectIdOwnerMap<LazyObjectIdSetFile.Entry> r = new global::NGit.ObjectIdOwnerMap<LazyObjectIdSetFile.Entry>();
		try {
			using (FileInputStream fin = new FileInputStream(src))
			using (Reader rin = new InputStreamReader(fin, StandardCharsets.UTF_8))
			using (BufferedReader br = new BufferedReader(rin))
			{
				MutableObjectId id = new MutableObjectId();
				for (string line; (line = br.ReadLine()) != null; ) {
					id.FromString(line);
					if (!r.Contains(id)) {
						r.Add<LazyObjectIdSetFile.Entry>(new LazyObjectIdSetFile.Entry(id));
					}
				}
			}
		}
		catch (System.IO.IOException e) {
			// Ignore IO errors accessing the lazy set.
		}
		return r;
	}

	internal class Entry : global::NGit.ObjectIdOwnerMap.Entry {
		internal Entry(AnyObjectId id) : base(id) {
		}
	}
}
