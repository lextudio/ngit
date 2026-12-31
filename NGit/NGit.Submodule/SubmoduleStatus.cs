/*
 * Copyright (C) 2011, GitHub Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Submodule;

using Sharpen;
using ObjectId = NGit.ObjectId;

/// <summary>Status class containing the type, path, and commit id of the submodule.</summary>
public class SubmoduleStatus {
	private readonly SubmoduleStatusType type;

	private readonly string path;

	private readonly ObjectId indexId;

	private readonly ObjectId headId;

	/// <summary>Create submodule status</summary>
	/// <param name="type">
	/// a <see cref="SubmoduleStatusType"/>
	///            object.
	/// </param>
	/// <param name="path">submodule path</param>
	/// <param name="indexId">an <see cref="ObjectId"/> object.</param>
	public SubmoduleStatus(SubmoduleStatusType type, string path, ObjectId indexId) : this(type, path, indexId, null) {
	}

	/// <summary>Create submodule status</summary>
	/// <param name="type">
	/// a <see cref="SubmoduleStatusType"/>
	///            object.
	/// </param>
	/// <param name="path">submodule path</param>
	/// <param name="indexId">index id</param>
	/// <param name="headId">head id</param>
	public SubmoduleStatus(SubmoduleStatusType type, string path, ObjectId indexId, ObjectId headId) {
		this.type = type;
		this.path = path;
		this.indexId = indexId;
		this.headId = headId;
	}

	/// <summary>Get type</summary>
	/// <value>type</value>
	public virtual SubmoduleStatusType Type => type;

	/// <summary>Get submodule path</summary>
	/// <value>path submodule path</value>
	public virtual string Path => path;

	/// <summary>Get index object id</summary>
	/// <value>index object id</value>
	public virtual ObjectId IndexId => indexId;

	/// <summary>Get HEAD object id</summary>
	/// <value>HEAD object id</value>
	public virtual ObjectId HeadId => headId;
}
