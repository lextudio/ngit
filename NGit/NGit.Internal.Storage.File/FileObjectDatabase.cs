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
using ICommitGraph = NGit.Internal.Storage.Commitgraph.ICommitGraph;
using ObjectDatabase = NGit.ObjectDatabase;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;

public abstract class FileObjectDatabase : ObjectDatabase {
	internal class InsertLooseObjectResult : Sharpen.Enum {
		[Sharpen.JavaName("INSERTED")] public static readonly InsertLooseObjectResult Inserted = (InsertLooseObjectResult)new InsertLooseObjectResult().Init("INSERTED", 0);

		[Sharpen.JavaName("EXISTS_PACKED")] public static readonly InsertLooseObjectResult ExistsPacked = (InsertLooseObjectResult)new InsertLooseObjectResult().Init("EXISTS_PACKED", 1);

		[Sharpen.JavaName("EXISTS_LOOSE")] public static readonly InsertLooseObjectResult ExistsLoose = (InsertLooseObjectResult)new InsertLooseObjectResult().Init("EXISTS_LOOSE", 2);

		[Sharpen.JavaName("FAILURE")] public static readonly InsertLooseObjectResult Failure = (InsertLooseObjectResult)new InsertLooseObjectResult().Init("FAILURE", 3);

		private static readonly InsertLooseObjectResult[] values_ = { Inserted, ExistsPacked, ExistsLoose, Failure };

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
		return new ObjectDirectoryInserter(this, Config);
	}

	internal abstract void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id);

	internal abstract global::NGit.Config Config { get; }

	internal abstract global::NGit.Util.FS FS { get; }

	internal abstract void SelectObjectRepresentation(PackWriter packer, ObjectToPack otp, WindowCursor curs);

	public abstract File Directory { get; }

	public abstract File FileFor(AnyObjectId id);

	internal abstract ObjectLoader OpenObject(WindowCursor curs, AnyObjectId objectId);

	internal abstract long GetObjectSize(WindowCursor curs, AnyObjectId objectId);

	internal abstract ObjectLoader OpenLooseObject(WindowCursor curs, AnyObjectId id);

	internal abstract FileObjectDatabase.InsertLooseObjectResult InsertUnpackedObject(File tmp, ObjectId id, bool createDuplicate);

	public abstract Pack OpenPack(File pack);

	public abstract Collection<Pack> Packs { get; }

	public abstract Optional<ICommitGraph> CommitGraph { get; }
}
