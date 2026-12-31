/*
 * Copyright (C) 2018, Google LLC. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Submodule;

using Sharpen;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using JGitText = NGit.Internal.JGitText;
using ObjectChecker = NGit.ObjectChecker;

/// <summary>
/// Validations for the git submodule fields (name, path, uri).
///
/// Invalid values in these fields can cause security problems as reported in
/// CVE-2018-11235 and CVE-2018-17456
/// </summary>
public class SubmoduleValidator {
	/// <summary>Error validating a git submodule declaration</summary>
	public class SubmoduleValidationException : System.Exception {
		internal readonly ObjectChecker.ErrorType fsckMessageId;

		/// <param name="message">Description of the problem</param>
		/// <param name="fsckMessageId">
		/// Error identifier, following the git fsck
		///            fsck.&lt;msg-id&gt; format
		/// </param>
		internal SubmoduleValidationException(string message, ObjectChecker.ErrorType fsckMessageId) : base(message) {
			this.fsckMessageId = fsckMessageId;
		}

		/// <summary>Get the error identifier</summary>
		/// <value>the error identifier</value>
		public virtual ObjectChecker.ErrorType FsckMessageId => fsckMessageId;
	}

	/// <summary>Validate name for a submodule</summary>
	/// <param name="name">name of a submodule</param>
	/// <exception cref="SubmoduleValidator.SubmoduleValidationException">name doesn't seem valid (detail in message)</exception>
	public static void AssertValidSubmoduleName(string name) {
		if (name.Contains("/../") || name.Contains("\\..\\") || name.StartsWithOrdinal("../") || name.StartsWithOrdinal("..\\") || name.EndsWithOrdinal("/..") || name.EndsWithOrdinal("\\..")) {
			//$NON-NLS-1$ //$NON-NLS-2$
			// Submodule names are used to store the submodule repositories
			// under $GIT_DIR/modules. Having ".." in submodule names makes a
			// vulnerability (CVE-2018-11235
			// https://bugs.eclipse.org/bugs/show_bug.cgi?id=535027#c0)
			// Reject names containing ".." path segments. We don't
			// automatically replace these characters or canonicalize by
			// regarding the name as a file path.
			// Since Path class is platform dependent, we manually check '/' and
			// '\\' patterns here.
			throw new SubmoduleValidator.SubmoduleValidationException(MessageFormat.Format(JGitText.Get().invalidNameContainsDotDot, name), ObjectChecker.ErrorType.GITMODULES_NAME);
		}
		if (name.StartsWithOrdinal("-")) {
			//$NON-NLS-1$
			throw new SubmoduleValidator.SubmoduleValidationException(MessageFormat.Format(JGitText.Get().submoduleNameInvalid, name), ObjectChecker.ErrorType.GITMODULES_NAME);
		}
	}

	/// <summary>Validate URI for a submodule</summary>
	/// <param name="uri">uri of a submodule</param>
	/// <exception cref="SubmoduleValidator.SubmoduleValidationException">uri doesn't seem valid</exception>
	public static void AssertValidSubmoduleUri(string uri) {
		if (uri.StartsWithOrdinal("-")) {
			//$NON-NLS-1$
			throw new SubmoduleValidator.SubmoduleValidationException(MessageFormat.Format(JGitText.Get().submoduleUrlInvalid, uri), ObjectChecker.ErrorType.GITMODULES_URL);
		}
	}

	/// <summary>Validate path for a submodule</summary>
	/// <param name="path">path of a submodule</param>
	/// <exception cref="SubmoduleValidator.SubmoduleValidationException">path doesn't look right</exception>
	public static void AssertValidSubmodulePath(string path) {
		if (path.StartsWithOrdinal("-")) {
			//$NON-NLS-1$
			throw new SubmoduleValidator.SubmoduleValidationException(MessageFormat.Format(JGitText.Get().submodulePathInvalid, path), ObjectChecker.ErrorType.GITMODULES_PATH);
		}
	}

	/// <summary>
	/// Validate a path that will be materialized inside <c>workTree</c> by a
	/// checkout or copy. Separate from <see cref="SubmoduleValidator.AssertValidSubmodulePath"/>
	/// so its stricter platform checks are not applied to <c>.gitmodules</c>
	/// validation on the receive path.
	/// </summary>
	/// <param name="workTree">work tree the path is resolved under</param>
	/// <param name="path">manifest- or config-controlled path, slash-separated</param>
	/// <exception cref="SubmoduleValidator.SubmoduleValidationException">the path is not confined to <c>workTree</c></exception>
	/// <exception cref="System.IO.IOException">the filesystem could not be inspected</exception>
	/// <remarks>
	/// This is a point-in-time check, not race-free confinement. A path
	/// component could be replaced with a symlink between the check and the
	/// write, so call it immediately before the write.
	/// </remarks>
	public static void AssertPathInTree(File workTree, string path) {
		try {
			(new ObjectChecker()).SetSafeForMacOS(true).SetSafeForWindows(true).CheckPath(path);
		}
		catch (CorruptObjectException e) {
			SubmoduleValidator.SubmoduleValidationException sve = new SubmoduleValidator.SubmoduleValidationException(MessageFormat.Format(JGitText.Get().submodulePathInvalid, path), ObjectChecker.ErrorType.GITMODULES_PATH);
			sve.InitCause(e);
			throw sve;
		}
		Path current = workTree.ToPath();
		foreach (string segment in path.SplitRegex("/")) {
			//$NON-NLS-1$
			if (segment.IsEmpty()) {
				continue;
			}
			current = current.Resolve(segment);
			if (Files.IsSymbolicLink(current)) {
				throw new SubmoduleValidator.SubmoduleValidationException(MessageFormat.Format(JGitText.Get().submodulePathInvalid, path), ObjectChecker.ErrorType.GITMODULES_PATH);
			}
		}
	}

	/// <summary>Validate a .gitmodules file</summary>
	/// <param name="gitModulesContents">Contents of a .gitmodule file. They will be parsed internally.</param>
	/// <exception cref="SubmoduleValidator.SubmoduleValidationException">
	/// if the contents don't look like a configuration file or field
	///             values are not valid
	/// </exception>
	public static void AssertValidGitModulesFile(string gitModulesContents) {
		Config c = new Config();
		try {
			c.FromText(gitModulesContents);
			foreach (string subsection in c.GetSubsections(ConfigConstants.CONFIG_SUBMODULE_SECTION)) {
				AssertValidSubmoduleName(subsection);
				string url = c.GetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, subsection, ConfigConstants.CONFIG_KEY_URL);
				if (url != null) {
					AssertValidSubmoduleUri(url);
				}
				string path = c.GetString(ConfigConstants.CONFIG_SUBMODULE_SECTION, subsection, ConfigConstants.CONFIG_KEY_PATH);
				if (path != null) {
					AssertValidSubmodulePath(path);
				}
			}
		}
		catch (ConfigInvalidException e) {
			SubmoduleValidator.SubmoduleValidationException sve = new SubmoduleValidator.SubmoduleValidationException(JGitText.Get().invalidGitModules, ObjectChecker.ErrorType.GITMODULES_PARSE);
			sve.InitCause(e);
			throw sve;
		}
	}
}
