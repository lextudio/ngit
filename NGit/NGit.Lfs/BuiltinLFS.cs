/*
 * Copyright (C) 2017, Markus Duft <markus.duft@ssi-schaefer.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs;

using Sharpen;
using Attribute = NGit.Attributes.Attribute;
using ConfigConstants = NGit.ConfigConstants;
using LfsFactory = NGit.Util.LfsFactory;
using ObjectLoader = NGit.ObjectLoader;
using PrePushHook = NGit.Hooks.PrePushHook;
using Repository = NGit.Repository;

/// <summary>Implementation of <see cref="LfsFactory"/>, using built-in (optional) LFS support.</summary>
public class BuiltinLFS : LfsFactory {
	private BuiltinLFS() {
		SmudgeFilter.Register();
		CleanFilter.Register();
	}

	/// <summary>Activates the built-in LFS support.</summary>
	public static void Register() {
		LfsFactory.SetInstance(new BuiltinLFS());
	}

	public override bool IsAvailable => true;

	public override ObjectLoader ApplySmudgeFilter(Repository db, ObjectLoader loader, Attribute attribute) {
		if (IsEnabled(db) && (attribute == null || IsEnabled(db, attribute))) {
			return LfsBlobFilter.SmudgeLfsBlob(db, loader);
		}
		return loader;
	}

	public override LfsFactory.LfsInputStream ApplyCleanFilter(Repository db, InputStream input, long length, Attribute attribute) {
		if (IsEnabled(db, attribute)) {
			return new LfsFactory.LfsInputStream(LfsBlobFilter.CleanLfsBlob(db, input));
		}
		return new LfsFactory.LfsInputStream(input, length);
	}

	public override PrePushHook GetPrePushHook(Repository repo, PrintStream outputStream) {
		if (IsEnabled(repo)) {
			return new LfsPrePushHook(repo, outputStream);
		}
		return null;
	}

	public override PrePushHook GetPrePushHook(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		if (IsEnabled(repo)) {
			return new LfsPrePushHook(repo, outputStream, errorStream);
		}
		return null;
	}

	/// <param name="db">the repository</param>
	/// <returns>whether LFS is requested for the given repo.</returns>
	public override bool IsEnabled(Repository db) {
		if (db == null) {
			return false;
		}
		return db.GetConfig().GetBoolean(ConfigConstants.CONFIG_FILTER_SECTION, ConfigConstants.CONFIG_SECTION_LFS, ConfigConstants.CONFIG_KEY_USEJGITBUILTIN, false);
	}

	/// <param name="db">the repository</param>
	/// <param name="attribute">the attribute to check</param>
	/// <returns>
	/// whether LFS filter is enabled for the given .gitattribute
	///         attribute.
	/// </returns>
	private bool IsEnabled(Repository db, Attribute attribute) {
		if (attribute == null) {
			return false;
		}
		return IsEnabled(db) && ConfigConstants.CONFIG_SECTION_LFS.Equals(attribute.Value);
	}

	public override LfsFactory.LfsInstallCommand InstallCommand => new InstallBuiltinLfsCommand();
}
