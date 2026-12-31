/*
 * Copyright (C) 2025, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Blame.Cache;

using Sharpen;
using ObjectId = NGit.ObjectId;
using Repository = NGit.Repository;

/// <summary>Keeps the blame information for a path at certain commit.</summary>
/// <remarks>If there is a result, it covers the whole file at that revision</remarks>
[Sharpen.JavaName("BlameCache")]
public interface IBlameCache {
	/// <summary>Gets the blame of a path at a given commit if available.</summary>
	/// <param name="repo">repository containing the commit</param>
	/// <param name="commitId">we are looking at the file in this revision</param>
	/// <param name="path">path a file in the repo</param>
	/// <returns>the blame of a path at a given commit or null if not in cache</returns>
	/// <exception cref="System.IO.IOException">error retrieving/parsing values from storage</exception>
	/// <remarks>
	/// Since this cache is used in blame calculation, this get() method should
	/// only retrieve the cache value, and not re-trigger blame calculation. In
	/// other words, this acts as "getIfPresent", and not "computeIfAbsent".
	/// </remarks>
	List<CacheRegion> Get(Repository repo, ObjectId commitId, string path);
}

public sealed class BlameCacheLambda(System.Func<Repository, ObjectId, string, List<CacheRegion>> body) : IBlameCache {
	public List<CacheRegion> Get(Repository a0, ObjectId a1, string a2) {
		return body(a0, a1, a2);
	}
}
