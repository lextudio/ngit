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

/*
 * Enumeration of different statuses that a submodule can be in
 */
public class SubmoduleStatusType : Sharpen.Enum {
	/* Submodule's configuration is missing */
	public static readonly SubmoduleStatusType MISSING = (SubmoduleStatusType)new SubmoduleStatusType().Init("MISSING", 0);

	/* Submodule's Git repository is not initialized */
	public static readonly SubmoduleStatusType UNINITIALIZED = (SubmoduleStatusType)new SubmoduleStatusType().Init("UNINITIALIZED", 1);

	/* Submodule's Git repository is initialized */
	public static readonly SubmoduleStatusType INITIALIZED = (SubmoduleStatusType)new SubmoduleStatusType().Init("INITIALIZED", 2);

	/*
	 * Submodule commit checked out is different than the commit referenced in
	 * the index tree
	 */
	public static readonly SubmoduleStatusType REV_CHECKED_OUT = (SubmoduleStatusType)new SubmoduleStatusType().Init("REV_CHECKED_OUT", 3);

	private static readonly SubmoduleStatusType[] values_ = { MISSING, UNINITIALIZED, INITIALIZED, REV_CHECKED_OUT };

	public static SubmoduleStatusType[] Values() {
		return (SubmoduleStatusType[])values_.Clone();
	}

	public static SubmoduleStatusType ValueOf(string name) {
		return (SubmoduleStatusType)Sharpen.Enum.ValueOf(typeof(SubmoduleStatusType), name);
	}
}
