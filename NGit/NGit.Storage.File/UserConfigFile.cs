/*
 * Copyright (C) 2023, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Storage.File;

using Sharpen;
using Config = NGit.Config;
using FS = NGit.Util.FS;

/// <summary>
/// User (global) git config based on two possible locations,
/// <c>~/.gitconfig</c> and <c>$XDG_CONFIG_HOME/git/config</c>.
/// </summary>
/// <remarks>
/// For reading, both locations are considered, first the XDG file, then the file
/// in the home directory. All updates occur in the last file read that exists,
/// or in the home directory file if neither exists. In other words: if only the
/// XDG file exists, it is updated, otherwise the home directory file is updated.
/// </remarks>
public class UserConfigFile : FileBasedConfig {
	private readonly FileBasedConfig parent;

	/// <summary>Creates a new <see cref="UserConfigFile"/>.</summary>
	/// <param name="parent">parent <see cref="Config"/>; may be <c>null</c></param>
	/// <param name="config"><c>File</c> for <c>~/.gitconfig</c></param>
	/// <param name="xdgConfig"><c>File</c> for <c>$XDG_CONFIG_HOME/.gitconfig</c></param>
	/// <param name="fileSystem">
	/// <see cref="FS"/> to use for the two files; normally
	///            <see cref="FS.Detected"/>
	/// </param>
	public UserConfigFile(Config parent, global::Sharpen.File config, global::Sharpen.File xdgConfig, FS fileSystem) : base(new FileBasedConfig(parent, xdgConfig, fileSystem), config, fileSystem) {
		this.parent = (FileBasedConfig)BaseConfig;
	}

	public override void SetStringList(string section, string subsection, string name, List<string> values) {
		if (Exists() || !parent.Exists()) {
			base.SetStringList(section, subsection, name, values);
		}
		else {
			parent.SetStringList(section, subsection, name, values);
		}
	}

	public override void Unset(string section, string subsection, string name) {
		if (Exists() || !parent.Exists()) {
			base.Unset(section, subsection, name);
		}
		else {
			parent.Unset(section, subsection, name);
		}
	}

	public override void UnsetSection(string section, string subsection) {
		if (Exists() || !parent.Exists()) {
			base.UnsetSection(section, subsection);
		}
		else {
			parent.UnsetSection(section, subsection);
		}
	}

	public override bool RemoveSection(string section, string subsection) {
		if (Exists() || !parent.Exists()) {
			return base.RemoveSection(section, subsection);
		}
		return parent.RemoveSection(section, subsection);
	}

	public override bool IsOutdated => base.IsOutdated || parent.IsOutdated;

	public override void Load() {
		if (base.IsOutdated) {
			base.Load();
		}
		if (parent.IsOutdated) {
			parent.Load();
		}
	}

	public override void Save() {
		if (Exists() || !parent.Exists()) {
			if (Exists() || !ToText().Strip().IsEmpty()) {
				base.Save();
			}
		}
		else {
			parent.Save();
		}
	}
}
