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

/*
 * Status class containing the type, path, and commit id of the submodule.
 */
public class SubmoduleStatus {
	private readonly SubmoduleStatusType type;

	private readonly string path;

	private readonly ObjectId indexId;

	private readonly ObjectId headId;

	/*
	 * Create submodule status
	 *
	 * @param type
	 *            a {@link org.eclipse.jgit.submodule.SubmoduleStatusType}
	 *            object.
	 * @param path
	 *            submodule path
	 * @param indexId
	 *            an {@link org.eclipse.jgit.lib.ObjectId} object.
	 */
	public SubmoduleStatus(SubmoduleStatusType type, string path, ObjectId indexId) : this(type, path, indexId, null) {
	}

	/*
	 * Create submodule status
	 *
	 * @param type
	 *            a {@link org.eclipse.jgit.submodule.SubmoduleStatusType}
	 *            object.
	 * @param path
	 *            submodule path
	 * @param indexId
	 *            index id
	 * @param headId
	 *            head id
	 */
	public SubmoduleStatus(SubmoduleStatusType type, string path, ObjectId indexId, ObjectId headId) {
		this.type = type;
		this.path = path;
		this.indexId = indexId;
		this.headId = headId;
	}

	/*
	 * Get type
	 *
	 * @return type
	 */
	public virtual SubmoduleStatusType GetType() {
		return type;
	}

	/*
	 * Get submodule path
	 *
	 * @return path submodule path
	 */
	public virtual string GetPath() {
		return path;
	}

	/*
	 * Get index object id
	 *
	 * @return index object id
	 */
	public virtual ObjectId GetIndexId() {
		return indexId;
	}

	/*
	 * Get HEAD object id
	 *
	 * @return HEAD object id
	 */
	public virtual ObjectId GetHeadId() {
		return headId;
	}
}
