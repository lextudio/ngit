/*
 * Copyright (C) 2015, 2021 Dariusz Luksza <dariusz@luksza.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Lib;

using Sharpen;
using LfsPointer = NGit.Lfs.LfsPointer;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectStream = NGit.ObjectStream;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>
/// Detects Large File pointers, as described in [1] in Git repository.
///
/// [1] https://github.com/github/git-lfs/blob/master/docs/spec.md
/// </summary>
public class LfsPointerFilter : TreeFilter {
	private LfsPointer pointer;

	/// <summary>Get the field <c>pointer</c>.</summary>
	/// <value><see cref="LfsPointer"/> or <c>null</c></value>
	public virtual LfsPointer Pointer => pointer;

	public override bool Include(TreeWalk walk) {
		pointer = null;
		if (walk.IsSubtree) {
			return walk.IsRecursive;
		}
		ObjectId objectId = walk.GetObjectId(0);
		ObjectLoader @object = walk.ObjectReader.Open(objectId);
		if (@object.Size > 1024) {
			return false;
		}
		try {
			using (ObjectStream stream = @object.OpenStream())
			{
				pointer = LfsPointer.ParseLfsPointer(stream);
				return pointer != null;
			}
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
			return false;
		}
	}

	public override bool ShouldBeRecursive() {
		return false;
	}

	public override TreeFilter Clone() {
		return new LfsPointerFilter();
	}
}
