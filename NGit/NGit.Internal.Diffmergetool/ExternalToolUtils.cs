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

/*
 * Utilities for diff- and merge-tools.
 */
public class ExternalToolUtils {
	/*
	 * Key for merge tool git configuration section
	 */
	public const string KEY_MERGE_TOOL = "mergetool";

	//$NON-NLS-1$
	/*
	 * Key for diff tool git configuration section
	 */
	public const string KEY_DIFF_TOOL = "difftool";

	//$NON-NLS-1$
	/*
	 * Prepare command for execution.
	 *
	 * @param command
	 *            the input "command" string
	 * @param localFile
	 *            the local file (ours)
	 * @param remoteFile
	 *            the remote file (theirs)
	 * @param mergedFile
	 *            the merged file (worktree)
	 * @param baseFile
	 *            the base file (can be null)
	 * @return the prepared (with replaced variables) command string
	 * @throws IOException
	 *             if an IO error occurred
	 */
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

	/*
	 * Prepare environment needed for execution.
	 *
	 * @param gitDir
	 *            the .git directory
	 * @param localFile
	 *            the local file (ours)
	 * @param remoteFile
	 *            the remote file (theirs)
	 * @param mergedFile
	 *            the merged file (worktree)
	 * @param baseFile
	 *            the base file (can be null)
	 * @return the environment map with variables and values (file paths)
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public static Map<string, string> PrepareEnvironment(File gitDir, FileElement localFile, FileElement remoteFile, FileElement mergedFile, FileElement baseFile) {
		Map<string, string> env = new TreeMap<string, string>();
		if (gitDir != null) {
			env.Put(Constants.GIT_DIR_KEY, gitDir.GetAbsolutePath());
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

	/*
	 * Quote path
	 *
	 * @param path
	 *            the path to be quoted
	 * @return quoted path if it contains spaces
	 */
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

	/*
	 * Whether tool is available
	 *
	 * @param fs
	 *            the file system abstraction
	 * @param gitDir
	 *            the .git directory
	 * @param directory
	 *            the working directory
	 * @param path
	 *            the tool path
	 * @return true if tool available and false otherwise
	 */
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

	/*
	 * Create sorted tool set
	 *
	 * @param defaultName
	 *            the default tool name
	 * @param userDefinedNames
	 *            the user defined tool names
	 * @param preDefinedNames
	 *            the pre defined tool names
	 * @return the sorted tool names set: first element is default tool name if
	 *         valid, then user defined tool names and then pre defined tool
	 *         names
	 */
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

	/*
	 * Provides {@link Optional} with the name of an external tool if specified
	 * in git configuration for a path.
	 *
	 * The formed git configuration results from global rules as well as merged
	 * rules from info and worktree attributes.
	 *
	 * Triggers {@link TreeWalk} until specified path found in the tree.
	 *
	 * @param repository
	 *            target repository to traverse into
	 * @param path
	 *            path to the node in repository to parse git attributes for
	 * @param toolKey
	 *            config key name for the tool
	 * @return attribute value for the given tool key if set
	 * @throws ToolException
	 *             if the tool failed
	 */
	public static Optional<string> GetExternalToolFromAttributes(Repository repository, string path, string toolKey) {
		try {
			WorkingTreeIterator treeIterator = new FileTreeIterator(repository);
			using (TreeWalk walk = new TreeWalk(repository))
			{
				walk.AddTree(treeIterator);
				walk.SetFilter(new NotIgnoredFilter(0));
				while (walk.Next()) {
					string treePath = walk.GetPathString();
					if (treePath.Equals(path)) {
						Attributes attrs = walk.GetAttributes();
						if (attrs.ContainsKey(toolKey)) {
							return Optional.Of<string>(attrs.GetValue(toolKey));
						}
					}
					if (walk.IsSubtree()) {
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
