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

/*
 * Validations for the git submodule fields (name, path, uri).
 *
 * Invalid values in these fields can cause security problems as reported in
 * CVE-2018-11235 and CVE-2018-17456
 */
public class SubmoduleValidator {
	/*
	 * Error validating a git submodule declaration
	 */
	public class SubmoduleValidationException : System.Exception {
		internal readonly ObjectChecker.ErrorType fsckMessageId;

		/*
		 * @param message
		 *            Description of the problem
		 * @param fsckMessageId
		 *            Error identifier, following the git fsck
		 *            fsck.&lt;msg-id&gt; format
		 */
		internal SubmoduleValidationException(string message, ObjectChecker.ErrorType fsckMessageId) : base(message) {
			this.fsckMessageId = fsckMessageId;
		}

		/*
		 * Get the error identifier
		 *
		 * @return the error identifier
		 */
		public virtual ObjectChecker.ErrorType GetFsckMessageId() {
			return fsckMessageId;
		}
	}

	/*
	 * Validate name for a submodule
	 *
	 * @param name
	 *            name of a submodule
	 * @throws SubmoduleValidationException
	 *             name doesn't seem valid (detail in message)
	 */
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

	/*
	 * Validate URI for a submodule
	 *
	 * @param uri
	 *            uri of a submodule
	 * @throws SubmoduleValidationException
	 *             uri doesn't seem valid
	 */
	public static void AssertValidSubmoduleUri(string uri) {
		if (uri.StartsWithOrdinal("-")) {
			//$NON-NLS-1$
			throw new SubmoduleValidator.SubmoduleValidationException(MessageFormat.Format(JGitText.Get().submoduleUrlInvalid, uri), ObjectChecker.ErrorType.GITMODULES_URL);
		}
	}

	/*
	 * Validate path for a submodule
	 *
	 * @param path
	 *            path of a submodule
	 * @throws SubmoduleValidationException
	 *             path doesn't look right
	 */
	public static void AssertValidSubmodulePath(string path) {
		if (path.StartsWithOrdinal("-")) {
			//$NON-NLS-1$
			throw new SubmoduleValidator.SubmoduleValidationException(MessageFormat.Format(JGitText.Get().submodulePathInvalid, path), ObjectChecker.ErrorType.GITMODULES_PATH);
		}
	}

	/*
	 * Validate a path that will be materialized inside {@code workTree} by a
	 * checkout or copy. Separate from {@link #assertValidSubmodulePath(String)}
	 * so its stricter platform checks are not applied to {@code .gitmodules}
	 * validation on the receive path.
	 * <p>
	 * This is a point-in-time check, not race-free confinement. A path
	 * component could be replaced with a symlink between the check and the
	 * write, so call it immediately before the write.
	 *
	 * @param workTree
	 *            work tree the path is resolved under
	 * @param path
	 *            manifest- or config-controlled path, slash-separated
	 * @throws SubmoduleValidationException
	 *             the path is not confined to {@code workTree}
	 * @throws IOException
	 *             the filesystem could not be inspected
	 */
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

	/*
	 * Validate a .gitmodules file
	 *
	 * @param gitModulesContents
	 *            Contents of a .gitmodule file. They will be parsed internally.
	 * @throws SubmoduleValidationException
	 *             if the contents don't look like a configuration file or field
	 *             values are not valid
	 */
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
