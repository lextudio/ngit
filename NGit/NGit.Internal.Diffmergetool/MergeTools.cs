/*
 * Copyright (C) 2018-2022, Andre Bossert <andre.bossert@siemens.com>
 * Copyright (C) 2019, Tim Neumann <tim.neumann@advantest.com>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Diffmergetool;

using Sharpen;
using BooleanTriState = NGit.Internal.BooleanTriState;
using FS = NGit.Util.FS;
using JGitText = NGit.Internal.JGitText;
using Repository = NGit.Repository;
using StoredConfig = NGit.StoredConfig;
using StringUtils = NGit.Util.StringUtils;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Manages merge tools.</summary>
public class MergeTools {
	private readonly FS fs;

	private readonly File gitDir;

	private readonly File workTree;

	private readonly MergeToolConfig config;

	private readonly Repository repo;

	private readonly Map<string, IExternalMergeTool> predefinedTools;

	private readonly Map<string, IExternalMergeTool> userDefinedTools;

	/// <summary>Creates the external merge-tools manager for given repository.</summary>
	/// <param name="repo">the repository</param>
	public MergeTools(Repository repo) : this(repo, repo.GetConfig()) {
	}

	/// <summary>Creates the external diff-tools manager for given configuration.</summary>
	/// <param name="config">the git configuration</param>
	public MergeTools(StoredConfig config) : this(null, config) {
	}

	private MergeTools(Repository repo, StoredConfig config) {
		this.repo = repo;
		this.config = config.Get<MergeToolConfig>(MergeToolConfig.Key);
		this.gitDir = repo == null ? null : repo.Directory;
		this.fs = repo == null ? FS.Detected : repo.FS;
		this.workTree = repo == null ? null : repo.WorkTree;
		predefinedTools = SetupPredefinedTools();
		userDefinedTools = SetupUserDefinedTools(predefinedTools);
	}

	/// <summary>Merge two versions of a file with optional base file.</summary>
	/// <param name="localFile">The local/left version of the file.</param>
	/// <param name="remoteFile">The remote/right version of the file.</param>
	/// <param name="mergedFile">The file for the result.</param>
	/// <param name="baseFile">The base version of the file. May be null.</param>
	/// <param name="tempDir">The tmepDir used for the files. May be null.</param>
	/// <param name="toolName">
	/// Optionally the name of the tool to use. If not given the
	///            default tool will be used.
	/// </param>
	/// <param name="prompt">
	/// Optionally a flag whether to prompt the user before compare.
	///            If not given the default will be used.
	/// </param>
	/// <param name="gui">A flag whether to prefer a gui tool.</param>
	/// <param name="promptHandler">
	/// The handler to use when needing to prompt the user if he wants
	///            to continue.
	/// </param>
	/// <param name="noToolHandler">
	/// The handler to use when needing to inform the user, that no
	///            tool is configured.
	/// </param>
	/// <returns>the optional result of executing the tool if it was executed</returns>
	/// <exception cref="ToolException">when the tool fails</exception>
	public virtual Optional<FS.ExecutionResult> Merge(FileElement localFile, FileElement remoteFile, FileElement mergedFile, FileElement baseFile, File tempDir, Optional<string> toolName, BooleanTriState prompt, bool gui, IPromptContinueHandler promptHandler, IInformNoToolHandler noToolHandler) {
		string toolNameToUse;
		if (toolName == null) {
			throw new ToolException(JGitText.Get().diffToolNullError);
		}
		if (toolName.IsPresent()) {
			toolNameToUse = toolName.Get();
		}
		else {
			toolNameToUse = GetDefaultToolName(gui);
			if (StringUtils.IsEmptyOrNull(toolNameToUse)) {
				noToolHandler.Inform(new ArrayList<string>(predefinedTools.KeySet()));
				toolNameToUse = FirstAvailableTool;
			}
		}
		if (StringUtils.IsEmptyOrNull(toolNameToUse)) {
			throw new ToolException(JGitText.Get().diffToolNotGivenError);
		}
		bool doPrompt;
		if (prompt != BooleanTriState.Unset) {
			doPrompt = prompt == BooleanTriState.True;
		}
		else {
			doPrompt = IsInteractive;
		}
		if (doPrompt) {
			if (!promptHandler.Prompt(toolNameToUse)) {
				return Optional.Empty<FS.ExecutionResult>();
			}
		}
		IExternalMergeTool tool = GetTool(toolNameToUse);
		if (tool == null) {
			throw new ToolException("External merge tool is not defined: " + toolNameToUse);
			//$NON-NLS-1$
		}
		return Optional.Of<FS.ExecutionResult>(Merge(localFile, remoteFile, mergedFile, baseFile, tempDir, tool));
	}

	/// <summary>Merge two versions of a file with optional base file.</summary>
	/// <param name="localFile">the local file element</param>
	/// <param name="remoteFile">the remote file element</param>
	/// <param name="mergedFile">the merged file element</param>
	/// <param name="baseFile">the base file element (can be null)</param>
	/// <param name="tempDir">
	/// the temporary directory (needed for backup and auto-remove,
	///            can be null)
	/// </param>
	/// <param name="tool">the selected tool</param>
	/// <returns>the execution result from tool</returns>
	/// <exception cref="ToolException">if the tool failed</exception>
	public virtual FS.ExecutionResult Merge(FileElement localFile, FileElement remoteFile, FileElement mergedFile, FileElement baseFile, File tempDir, IExternalMergeTool tool) {
		FileElement backup = null;
		FS.ExecutionResult result = null;
		try {
			// create additional backup file (copy worktree file)
			backup = CreateBackupFile(mergedFile, tempDir != null ? tempDir : workTree);
			// prepare the command (replace the file paths)
			string command = ExternalToolUtils.PrepareCommand(tool.GetCommand(baseFile != null), localFile, remoteFile, mergedFile, baseFile);
			// prepare the environment
			Map<string, string> env = ExternalToolUtils.PrepareEnvironment(gitDir, localFile, remoteFile, mergedFile, baseFile);
			bool trust = tool.TrustExitCode == BooleanTriState.True;
			// execute the tool
			CommandExecutor cmdExec = new CommandExecutor(fs, trust);
			result = cmdExec.Run(command, workTree, env);
			// keep backup as .orig file
			if (backup != null) {
				KeepBackupFile(mergedFile.Path, backup);
			}
			return result;
		}
		catch (System.IO.IOException e) {
			throw new ToolException(e);
		}
		catch (System.Threading.ThreadInterruptedException e) {
			throw new ToolException(e);
		}
		finally {
			// always delete backup file (ignore that it was may be already
			// moved to keep-backup file)
			if (backup != null) {
				backup.CleanTemporaries();
			}
			// if the tool returns an error and keepTemporaries is set to true,
			// then these temporary files will be preserved
			if (!((result == null) && config.IsKeepTemporaries)) {
				// delete the files
				localFile.CleanTemporaries();
				remoteFile.CleanTemporaries();
				if (baseFile != null) {
					baseFile.CleanTemporaries();
				}
				// delete temporary directory if needed
				if (config.IsWriteToTemp && (tempDir != null) && tempDir.Exists()) {
					tempDir.Delete();
				}
			}
		}
	}

	private FileElement CreateBackupFile(FileElement from, File toParentDir) {
		FileElement backup = null;
		Path path = Paths.Get(from.Path);
		if (Files.Exists(path)) {
			backup = new FileElement(from.Path, FileElement.Type.Backup);
			Files.Copy(path, backup.CreateTempFile(toParentDir).ToPath(), StandardCopyOption.REPLACE_EXISTING);
		}
		return backup;
	}

	/// <summary>Create temporary directory.</summary>
	/// <returns>
	/// the created temporary directory if (mergetol.writeToTemp == true)
	///         or null if not configured or false.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual File CreateTempDirectory() {
		return config.IsWriteToTemp ? Files.CreateTempDirectory("jgit-mergetool-").ToFile() : null;
	}

	/// <summary>Get user defined tool names.</summary>
	/// <value>the user defined tool names</value>
	public virtual Set<string> UserDefinedToolNames => userDefinedTools.KeySet();

	/// <summary>Get predefined tool names</summary>
	/// <value>the predefined tool names</value>
	public virtual Set<string> PredefinedToolNames => predefinedTools.KeySet();

	/// <summary>Get all tool names.</summary>
	/// <value>
	/// the all tool names (default or available tool name is the first
	///         in the set)
	/// </value>
	public virtual Set<string> AllToolNames {
		get {
			string defaultName = GetDefaultToolName(false);
			if (defaultName == null) {
				defaultName = FirstAvailableTool;
			}
			return ExternalToolUtils.CreateSortedToolSet(defaultName, UserDefinedToolNames, PredefinedToolNames);
		}
	}

	/// <summary>
	/// Provides <c>Optional</c> with the name of an external merge tool if
	/// specified in git configuration for a path.
	///
	/// The formed git configuration results from global rules as well as merged
	/// rules from info and worktree attributes.
	///
	/// Triggers <see cref="TreeWalk"/> until specified path found in the tree.
	/// </summary>
	/// <param name="path">path to the node in repository to parse git attributes for</param>
	/// <returns>name of the difftool if set</returns>
	/// <exception cref="ToolException">if the tool failed</exception>
	public virtual Optional<string> GetExternalToolFromAttributes(string path) {
		return ExternalToolUtils.GetExternalToolFromAttributes(repo, path, ExternalToolUtils.KeyMergeTool);
	}

	/// <summary>Checks the availability of the predefined tools in the system.</summary>
	/// <value>set of predefined available tools</value>
	public virtual Set<string> PredefinedAvailableTools {
		get {
			Map<string, IExternalMergeTool> defTools = GetPredefinedTools(true);
			Set<string> availableTools = new LinkedHashSet<string>();
			foreach (Map.Entry<string, IExternalMergeTool> elem in defTools.EntrySet()) {
				if (elem.GetValue().IsAvailable) {
					availableTools.Add(elem.GetKey());
				}
			}
			return availableTools;
		}
	}

	/// <summary>Get user defined tools</summary>
	/// <value>the user defined tools</value>
	public virtual Map<string, IExternalMergeTool> UserDefinedTools => Collections.UnmodifiableMap<string, IExternalMergeTool>(userDefinedTools);

	/// <summary>Get predefined tools map.</summary>
	/// <param name="checkAvailability">
	/// true: for checking if tools can be executed; ATTENTION: this
	///            check took some time, do not execute often (store the map for
	///            other actions); false: availability is NOT checked:
	///            isAvailable() returns default false is this case!
	/// </param>
	/// <returns>
	/// the predefined tools with optionally checked availability (long
	///         running operation)
	/// </returns>
	public virtual Map<string, IExternalMergeTool> GetPredefinedTools(bool checkAvailability) {
		if (checkAvailability) {
			foreach (IExternalMergeTool tool in predefinedTools.Values()) {
				PreDefinedMergeTool predefTool = (PreDefinedMergeTool)tool;
				predefTool.SetAvailable(ExternalToolUtils.IsToolAvailable(fs, gitDir, workTree, predefTool.Path));
			}
		}
		return Collections.UnmodifiableMap<string, IExternalMergeTool>(predefinedTools);
	}

	/// <summary>Get first available tool name.</summary>
	/// <value>the name of first available predefined tool or null</value>
	public virtual string FirstAvailableTool {
		get {
			string name = null;
			foreach (IExternalMergeTool tool in predefinedTools.Values()) {
				if (ExternalToolUtils.IsToolAvailable(fs, gitDir, workTree, tool.Path)) {
					name = tool.Name;
					break;
				}
			}
			return name;
		}
	}

	/// <summary>Is interactive merge (prompt enabled) ?</summary>
	/// <value>is interactive (config prompt enabled) ?</value>
	public virtual bool IsInteractive => config.IsPrompt;

	/// <summary>Get the default (gui-)tool name.</summary>
	/// <param name="gui">use the diff.guitool setting ?</param>
	/// <returns>the default tool name</returns>
	public virtual string GetDefaultToolName(bool gui) {
		return gui ? config.DefaultGuiToolName : config.DefaultToolName;
	}

	private IExternalMergeTool GetTool(string name) {
		IExternalMergeTool tool = userDefinedTools.Get(name);
		if (tool == null) {
			tool = predefinedTools.Get(name);
		}
		return tool;
	}

	private void KeepBackupFile(string mergedFilePath, FileElement backup) {
		if (config.IsKeepBackup) {
			Path backupPath = backup.File.ToPath();
			Files.Move(backupPath, backupPath.ResolveSibling(Paths.Get(mergedFilePath).GetFileName() + ".orig"), StandardCopyOption.REPLACE_EXISTING);
		}
	}

	private Map<string, IExternalMergeTool> SetupPredefinedTools() {
		Map<string, IExternalMergeTool> tools = new TreeMap<string, IExternalMergeTool>();
		foreach (CommandLineMergeTool tool in CommandLineMergeTool.Values()) {
			tools.Put(tool.Name(), new PreDefinedMergeTool(tool));
		}
		return tools;
	}

	private Map<string, IExternalMergeTool> SetupUserDefinedTools(Map<string, IExternalMergeTool> predefTools) {
		Map<string, IExternalMergeTool> tools = new TreeMap<string, IExternalMergeTool>();
		Map<string, IExternalMergeTool> userTools = config.Tools;
		foreach (string name in userTools.KeySet()) {
			IExternalMergeTool userTool = userTools.Get(name);
			// if mergetool.<name>.cmd is defined we have user defined tool
			if (userTool.Command != null) {
				tools.Put(name, userTool);
			}
			else if (userTool.Path != null) {
				// if mergetool.<name>.path is defined we just overload the path
				// of predefined tool
				PreDefinedMergeTool predefTool = (PreDefinedMergeTool)predefTools.Get(name);
				if (predefTool != null) {
					predefTool.SetPath(userTool.Path);
					if (userTool.TrustExitCode != BooleanTriState.Unset) {
						predefTool.SetTrustExitCode(userTool.TrustExitCode);
					}
				}
			}
		}
		return tools;
	}
}
