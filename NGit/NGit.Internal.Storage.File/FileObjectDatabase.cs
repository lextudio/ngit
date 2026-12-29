/*
 * Copyright (C) 2010, 2022 Google Inc. and others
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
using CommitGraph = NGit.Internal.Storage.Commitgraph.CommitGraph;
using Config = NGit.Config;
using FS = NGit.Util.FS;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;

public abstract class FileObjectDatabase : ObjectDatabase {
	internal class InsertLooseObjectResult : Sharpen.Enum {
		public static readonly InsertLooseObjectResult INSERTED = (InsertLooseObjectResult)new InsertLooseObjectResult().Init("INSERTED", 0);

		public static readonly InsertLooseObjectResult EXISTS_PACKED = (InsertLooseObjectResult)new InsertLooseObjectResult().Init("EXISTS_PACKED", 1);

		public static readonly InsertLooseObjectResult EXISTS_LOOSE = (InsertLooseObjectResult)new InsertLooseObjectResult().Init("EXISTS_LOOSE", 2);

		public static readonly InsertLooseObjectResult FAILURE = (InsertLooseObjectResult)new InsertLooseObjectResult().Init("FAILURE", 3);

		private static readonly InsertLooseObjectResult[] values_ = { INSERTED, EXISTS_PACKED, EXISTS_LOOSE, FAILURE };

		public static InsertLooseObjectResult[] Values() {
			return (InsertLooseObjectResult[])values_.Clone();
		}

		public static InsertLooseObjectResult ValueOf(string name) {
			return (InsertLooseObjectResult)Sharpen.Enum.ValueOf(typeof(InsertLooseObjectResult), name);
		}
	}

	public override ObjectReader NewReader() {
		return new WindowCursor(this);
	}

	public override ObjectDirectoryInserter NewInserter() {
		return new ObjectDirectoryInserter(this, GetConfig());
	}

	internal abstract void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id);

	internal abstract Config GetConfig();

	internal abstract FS GetFS();

	internal abstract void SelectObjectRepresentation(PackWriter packer, ObjectToPack otp, WindowCursor curs);

	public abstract File GetDirectory();

	public abstract File FileFor(AnyObjectId id);

	internal abstract ObjectLoader OpenObject(WindowCursor curs, AnyObjectId objectId);

	internal abstract long GetObjectSize(WindowCursor curs, AnyObjectId objectId);

	internal abstract ObjectLoader OpenLooseObject(WindowCursor curs, AnyObjectId id);

	internal abstract FileObjectDatabase.InsertLooseObjectResult InsertUnpackedObject(File tmp, ObjectId id, bool createDuplicate);

	public abstract Pack OpenPack(File pack);

	public abstract Collection<Pack> GetPacks();

	public abstract Optional<CommitGraph> GetCommitGraph();
}
