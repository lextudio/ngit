/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using Constants = NGit.Constants;
using FileMode = NGit.FileMode;
using IProgressMonitor = NGit.IProgressMonitor;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using RevTree = NGit.Revwalk.RevTree;

internal class BaseSearch {
	[Sharpen.JavaName("M_BLOB")] private static readonly int MBlob = FileMode.RegularFile.Bits;

	[Sharpen.JavaName("M_TREE")] private static readonly int MTree = FileMode.Tree.Bits;

	private readonly IProgressMonitor progress;

	private readonly ObjectReader reader;

	private readonly ObjectId[] baseTrees;

	private readonly global::NGit.ObjectIdOwnerMap<ObjectToPack> objectsMap;

	private readonly List<ObjectToPack> edgeObjects;

	private readonly IntSet alreadyProcessed;

	private readonly global::NGit.ObjectIdOwnerMap<BaseSearch.TreeWithData> treeCache;

	private readonly CanonicalTreeParser parser;

	private readonly MutableObjectId idBuf;

	internal BaseSearch(IProgressMonitor countingMonitor, Set<RevTree> bases, global::NGit.ObjectIdOwnerMap<ObjectToPack> objects, List<ObjectToPack> edges, ObjectReader or) {
		progress = countingMonitor;
		reader = or;
		baseTrees = bases.ToArray<ObjectId>(new ObjectId[0]);
		objectsMap = objects;
		edgeObjects = edges;
		alreadyProcessed = new IntSet();
		treeCache = new global::NGit.ObjectIdOwnerMap<BaseSearch.TreeWithData>();
		parser = new CanonicalTreeParser();
		idBuf = new MutableObjectId();
	}

	internal virtual void AddBase(int objectType, byte[] pathBuf, int pathLen, int pathHash) {
		int tailMode = ModeForType(objectType);
		if (tailMode == 0) {
			return;
		}
		if (!alreadyProcessed.Add(pathHash)) {
			return;
		}
		if (pathLen == 0) {
			foreach (ObjectId root in baseTrees) {
				Add(root, Constants.ObjTree, pathHash);
			}
			return;
		}
		int firstSlash = NextSlash(pathBuf, 0, pathLen);
		foreach (ObjectId root in baseTrees) {
			int ptr = 0;
			int end = firstSlash;
			int mode = end != pathLen ? MTree : tailMode;
			parser.Reset(ReadTree(root));
			while (!parser.Eof()) {
				int cmp = parser.PathCompare(pathBuf, ptr, end, mode);
				if (cmp < 0) {
					parser.Next();
					continue;
				}
				if (cmp > 0) {
					goto CHECK_BASE_continue;
				}
				if (end == pathLen) {
					if (parser.EntryFileMode.ObjectType == objectType) {
						idBuf.FromRaw(parser.IdBuffer(), parser.IdOffset());
						Add(idBuf, objectType, pathHash);
					}
					goto CHECK_BASE_continue;
				}
				if (!FileMode.Tree.Equals(parser.EntryRawMode)) {
					goto CHECK_BASE_continue;
				}
				ptr = end + 1;
				end = NextSlash(pathBuf, ptr, pathLen);
				mode = end != pathLen ? MTree : tailMode;
				idBuf.FromRaw(parser.IdBuffer(), parser.IdOffset());
				parser.Reset(ReadTree(idBuf));
			}
			CHECK_BASE_continue: ;
		}
	}

	private static int ModeForType(int typeCode) {
		switch (typeCode) {
		case Constants.ObjTree:
			return MTree;
		case Constants.ObjBlob:
			return MBlob;
		default:
			return 0;
		}
	}

	private static int NextSlash(byte[] pathBuf, int ptr, int end) {
		while (ptr < end && pathBuf[ptr] != '/') {
			ptr++;
		}
		return ptr;
	}

	private void Add(AnyObjectId id, int objectType, int pathHash) {
		ObjectToPack obj = new ObjectToPack(id, objectType);
		obj.SetEdge();
		obj.PathHash = pathHash;
		if (objectsMap.AddIfAbsent<ObjectToPack>(obj) == obj) {
			edgeObjects.Add(obj);
			progress.Update(1);
		}
	}

	private byte[] ReadTree(AnyObjectId id) {
		BaseSearch.TreeWithData tree = treeCache.Get(id);
		if (tree != null) {
			return tree.buf;
		}
		ObjectLoader ldr = reader.Open(id, Constants.ObjTree);
		byte[] buf = ldr.GetCachedBytes(Integer.MAX_VALUE);
		treeCache.Add<BaseSearch.TreeWithData>(new BaseSearch.TreeWithData(id, buf));
		return buf;
	}

	internal class TreeWithData : global::NGit.ObjectIdOwnerMap.Entry {
		internal readonly byte[] buf;

		internal TreeWithData(AnyObjectId id, byte[] buf) : base(id) {
			this.buf = buf;
		}
	}
}
