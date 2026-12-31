/*
 * Copyright (C) 2018-2021, Andre Bossert <andre.bossert@siemens.com>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Diffmergetool;

using Sharpen;
using Attributes = NGit.Attributes.Attributes;
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using NotIgnoredFilter = NGit.Treewalk.Filter.NotIgnoredFilter;
using Repository = NGit.Repository;
using RevisionSyntaxException = NGit.Errors.RevisionSyntaxException;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/// <summary>Utilities for diff- and merge-tools.</summary>
public class ExternalToolUtils {
	/// <summary>Key for merge tool git configuration section</summary>
	[Sharpen.JavaName("KEY_MERGE_TOOL")] public const string KeyMergeTool = "mergetool";

	//$NON-NLS-1$
	/// <summary>Key for diff tool git configuration section</summary>
	[Sharpen.JavaName("KEY_DIFF_TOOL")] public const string KeyDiffTool = "difftool";

	//$NON-NLS-1$
	/// <summary>Prepare command for execution.</summary>
	/// <param name="command">the input "command" string</param>
	/// <param name="localFile">the local file (ours)</param>
	/// <param name="remoteFile">the remote file (theirs)</param>
	/// <param name="mergedFile">the merged file (worktree)</param>
	/// <param name="baseFile">the base file (can be null)</param>
	/// <returns>the prepared (with replaced variables) command string</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static string PrepareCommand(string command, FileElement localFile, FileElement remoteFile, FileElement mergedFile, FileElement baseFile) {
		if (localFile != null) {
			command = localFile.ReplaceVariable(command);
		}
		if (remoteFile != null) {
			command = remoteFile.ReplaceVariable(command);
		}
		if (mergedFile != null) {
			command = mergedFile.ReplaceVariable(command);
		}
		if (baseFile != null) {
			command = baseFile.ReplaceVariable(command);
		}
		return command;
	}

	/// <summary>Prepare environment needed for execution.</summary>
	/// <param name="gitDir">the .git directory</param>
	/// <param name="localFile">the local file (ours)</param>
	/// <param name="remoteFile">the remote file (theirs)</param>
	/// <param name="mergedFile">the merged file (worktree)</param>
	/// <param name="baseFile">the base file (can be null)</param>
	/// <returns>the environment map with variables and values (file paths)</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static Map<string, string> PrepareEnvironment(File gitDir, FileElement localFile, FileElement remoteFile, FileElement mergedFile, FileElement baseFile) {
		Map<string, string> env = new TreeMap<string, string>();
		if (gitDir != null) {
			env.Put(Constants.GitDirKey, gitDir.GetAbsolutePath());
		}
		if (localFile != null) {
			localFile.AddToEnv(env);
		}
		if (remoteFile != null) {
			remoteFile.AddToEnv(env);
		}
		if (mergedFile != null) {
			mergedFile.AddToEnv(env);
		}
		if (baseFile != null) {
			baseFile.AddToEnv(env);
		}
		return env;
	}

	/// <summary>Quote path</summary>
	/// <param name="path">the path to be quoted</param>
	/// <returns>quoted path if it contains spaces</returns>
	public static string QuotePath(string path) {
		// handling of spaces in path
		if (path.Contains(" ")) {
			// add quotes before if needed
			if (!path.StartsWithOrdinal("\"")) {
				path = "\"" + path;
			}
			// add quotes after if needed
			if (!path.EndsWithOrdinal("\"")) {
				path = path + "\"";
			}
		}
		return path;
	}

	/// <summary>Whether tool is available</summary>
	/// <param name="fs">the file system abstraction</param>
	/// <param name="gitDir">the .git directory</param>
	/// <param name="directory">the working directory</param>
	/// <param name="path">the tool path</param>
	/// <returns>true if tool available and false otherwise</returns>
	public static bool IsToolAvailable(FS fs, File gitDir, File directory, string path) {
		bool available = true;
		try {
			CommandExecutor cmdExec = new CommandExecutor(fs, false);
			available = cmdExec.CheckExecutable(path, directory, PrepareEnvironment(gitDir, null, null, null, null));
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			available = false;
		}
		return available;
	}

	/// <summary>Create sorted tool set</summary>
	/// <param name="defaultName">the default tool name</param>
	/// <param name="userDefinedNames">the user defined tool names</param>
	/// <param name="preDefinedNames">the pre defined tool names</param>
	/// <returns>
	/// the sorted tool names set: first element is default tool name if
	///         valid, then user defined tool names and then pre defined tool
	///         names
	/// </returns>
	public static Set<string> CreateSortedToolSet(string defaultName, Set<string> userDefinedNames, Set<string> preDefinedNames) {
		Set<string> names = new LinkedHashSet<string>();
		if (defaultName != null) {
			// remove defaultName from both sets
			Set<string> namesPredef = new LinkedHashSet<string>();
			Set<string> namesUser = new LinkedHashSet<string>();
			namesUser.AddAll(userDefinedNames);
			namesUser.Remove(defaultName);
			namesPredef.AddAll(preDefinedNames);
			namesPredef.Remove(defaultName);
			// add defaultName as first in set
			names.Add(defaultName);
			names.AddAll(namesUser);
			names.AddAll(namesPredef);
		}
		else {
			names.AddAll(userDefinedNames);
			names.AddAll(preDefinedNames);
		}
		return names;
	}

	/// <summary>
	/// Provides <c>Optional</c> with the name of an external tool if specified
	/// in git configuration for a path.
	///
	/// The formed git configuration results from global rules as well as merged
	/// rules from info and worktree attributes.
	///
	/// Triggers <see cref="TreeWalk"/> until specified path found in the tree.
	/// </summary>
	/// <param name="repository">target repository to traverse into</param>
	/// <param name="path">path to the node in repository to parse git attributes for</param>
	/// <param name="toolKey">config key name for the tool</param>
	/// <returns>attribute value for the given tool key if set</returns>
	/// <exception cref="ToolException">if the tool failed</exception>
	public static Optional<string> GetExternalToolFromAttributes(Repository repository, string path, string toolKey) {
		try {
			WorkingTreeIterator treeIterator = new FileTreeIterator(repository);
			using (TreeWalk walk = new TreeWalk(repository))
			{
				walk.AddTree(treeIterator);
				walk.Filter = new NotIgnoredFilter(0);
				while (walk.Next()) {
					string treePath = walk.PathString;
					if (treePath.Equals(path)) {
						Attributes attrs = walk.Attributes;
						if (attrs.ContainsKey(toolKey)) {
							return Optional.Of<string>(attrs.GetValue(toolKey));
						}
					}
					if (walk.IsSubtree) {
						walk.EnterSubtree();
					}
				}
				// no external tool specified
				return Optional.Empty<string>();
			}
		}
		catch (RevisionSyntaxException e) {
			throw new ToolException(e);
		}
		catch (System.IO.IOException e) {
			throw new ToolException(e);
		}
	}
}
