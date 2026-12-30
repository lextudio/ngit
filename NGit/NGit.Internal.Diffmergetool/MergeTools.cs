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

/*
 * Manages merge tools.
 */
public class MergeTools {
	private readonly FS fs;

	private readonly File gitDir;

	private readonly File workTree;

	private readonly MergeToolConfig config;

	private readonly Repository repo;

	private readonly Map<string, ExternalMergeTool> predefinedTools;

	private readonly Map<string, ExternalMergeTool> userDefinedTools;

	/*
	 * Creates the external merge-tools manager for given repository.
	 *
	 * @param repo
	 *            the repository
	 */
	public MergeTools(Repository repo) : this(repo, repo.GetConfig()) {
	}

	/*
	 * Creates the external diff-tools manager for given configuration.
	 *
	 * @param config
	 *            the git configuration
	 */
	public MergeTools(StoredConfig config) : this(null, config) {
	}

	private MergeTools(Repository repo, StoredConfig config) {
		this.repo = repo;
		this.config = config.Get<MergeToolConfig>(MergeToolConfig.KEY);
		this.gitDir = repo == null ? null : repo.GetDirectory();
		this.fs = repo == null ? FS.DETECTED : repo.GetFS();
		this.workTree = repo == null ? null : repo.GetWorkTree();
		predefinedTools = SetupPredefinedTools();
		userDefinedTools = SetupUserDefinedTools(predefinedTools);
	}

	/*
	 * Merge two versions of a file with optional base file.
	 *
	 * @param localFile
	 *            The local/left version of the file.
	 * @param remoteFile
	 *            The remote/right version of the file.
	 * @param mergedFile
	 *            The file for the result.
	 * @param baseFile
	 *            The base version of the file. May be null.
	 * @param tempDir
	 *            The tmepDir used for the files. May be null.
	 * @param toolName
	 *            Optionally the name of the tool to use. If not given the
	 *            default tool will be used.
	 * @param prompt
	 *            Optionally a flag whether to prompt the user before compare.
	 *            If not given the default will be used.
	 * @param gui
	 *            A flag whether to prefer a gui tool.
	 * @param promptHandler
	 *            The handler to use when needing to prompt the user if he wants
	 *            to continue.
	 * @param noToolHandler
	 *            The handler to use when needing to inform the user, that no
	 *            tool is configured.
	 * @return the optional result of executing the tool if it was executed
	 * @throws ToolException
	 *             when the tool fails
	 */
	public virtual Optional<FS.ExecutionResult> Merge(FileElement localFile, FileElement remoteFile, FileElement mergedFile, FileElement baseFile, File tempDir, Optional<string> toolName, BooleanTriState prompt, bool gui, PromptContinueHandler promptHandler, InformNoToolHandler noToolHandler) {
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
				toolNameToUse = GetFirstAvailableTool();
			}
		}
		if (StringUtils.IsEmptyOrNull(toolNameToUse)) {
			throw new ToolException(JGitText.Get().diffToolNotGivenError);
		}
		bool doPrompt;
		if (prompt != BooleanTriState.UNSET) {
			doPrompt = prompt == BooleanTriState.TRUE;
		}
		else {
			doPrompt = IsInteractive();
		}
		if (doPrompt) {
			if (!promptHandler.Prompt(toolNameToUse)) {
				return Optional.Empty<FS.ExecutionResult>();
			}
		}
		ExternalMergeTool tool = GetTool(toolNameToUse);
		if (tool == null) {
			throw new ToolException("External merge tool is not defined: " + toolNameToUse);
			//$NON-NLS-1$
		}
		return Optional.Of<FS.ExecutionResult>(Merge(localFile, remoteFile, mergedFile, baseFile, tempDir, tool));
	}

	/*
	 * Merge two versions of a file with optional base file.
	 *
	 * @param localFile
	 *            the local file element
	 * @param remoteFile
	 *            the remote file element
	 * @param mergedFile
	 *            the merged file element
	 * @param baseFile
	 *            the base file element (can be null)
	 * @param tempDir
	 *            the temporary directory (needed for backup and auto-remove,
	 *            can be null)
	 * @param tool
	 *            the selected tool
	 * @return the execution result from tool
	 * @throws ToolException
	 *             if the tool failed
	 */
	public virtual FS.ExecutionResult Merge(FileElement localFile, FileElement remoteFile, FileElement mergedFile, FileElement baseFile, File tempDir, ExternalMergeTool tool) {
		FileElement backup = null;
		FS.ExecutionResult result = null;
		try {
			// create additional backup file (copy worktree file)
			backup = CreateBackupFile(mergedFile, tempDir != null ? tempDir : workTree);
			// prepare the command (replace the file paths)
			string command = ExternalToolUtils.PrepareCommand(tool.GetCommand(baseFile != null), localFile, remoteFile, mergedFile, baseFile);
			// prepare the environment
			Map<string, string> env = ExternalToolUtils.PrepareEnvironment(gitDir, localFile, remoteFile, mergedFile, baseFile);
			bool trust = tool.GetTrustExitCode() == BooleanTriState.TRUE;
			// execute the tool
			CommandExecutor cmdExec = new CommandExecutor(fs, trust);
			result = cmdExec.Run(command, workTree, env);
			// keep backup as .orig file
			if (backup != null) {
				KeepBackupFile(mergedFile.GetPath(), backup);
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
			if (!((result == null) && config.IsKeepTemporaries())) {
				// delete the files
				localFile.CleanTemporaries();
				remoteFile.CleanTemporaries();
				if (baseFile != null) {
					baseFile.CleanTemporaries();
				}
				// delete temporary directory if needed
				if (config.IsWriteToTemp() && (tempDir != null) && tempDir.Exists()) {
					tempDir.Delete();
				}
			}
		}
	}

	private FileElement CreateBackupFile(FileElement from, File toParentDir) {
		FileElement backup = null;
		Path path = Paths.Get(from.GetPath());
		if (Files.Exists(path)) {
			backup = new FileElement(from.GetPath(), FileElement.Type.BACKUP);
			Files.Copy(path, backup.CreateTempFile(toParentDir).ToPath(), StandardCopyOption.REPLACE_EXISTING);
		}
		return backup;
	}

	/*
	 * Create temporary directory.
	 *
	 * @return the created temporary directory if (mergetol.writeToTemp == true)
	 *         or null if not configured or false.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual File CreateTempDirectory() {
		return config.IsWriteToTemp() ? Files.CreateTempDirectory("jgit-mergetool-").ToFile() : null;
	}

	/*
	 * Get user defined tool names.
	 *
	 * @return the user defined tool names
	 */
	public virtual Set<string> GetUserDefinedToolNames() {
		return userDefinedTools.KeySet();
	}

	/*
	 * Get predefined tool names
	 *
	 * @return the predefined tool names
	 */
	public virtual Set<string> GetPredefinedToolNames() {
		return predefinedTools.KeySet();
	}

	/*
	 * Get all tool names.
	 *
	 * @return the all tool names (default or available tool name is the first
	 *         in the set)
	 */
	public virtual Set<string> GetAllToolNames() {
		string defaultName = GetDefaultToolName(false);
		if (defaultName == null) {
			defaultName = GetFirstAvailableTool();
		}
		return ExternalToolUtils.CreateSortedToolSet(defaultName, GetUserDefinedToolNames(), GetPredefinedToolNames());
	}

	/*
	 * Provides {@link Optional} with the name of an external merge tool if
	 * specified in git configuration for a path.
	 *
	 * The formed git configuration results from global rules as well as merged
	 * rules from info and worktree attributes.
	 *
	 * Triggers {@link TreeWalk} until specified path found in the tree.
	 *
	 * @param path
	 *            path to the node in repository to parse git attributes for
	 * @return name of the difftool if set
	 * @throws ToolException
	 *             if the tool failed
	 */
	public virtual Optional<string> GetExternalToolFromAttributes(string path) {
		return ExternalToolUtils.GetExternalToolFromAttributes(repo, path, ExternalToolUtils.KEY_MERGE_TOOL);
	}

	/*
	 * Checks the availability of the predefined tools in the system.
	 *
	 * @return set of predefined available tools
	 */
	public virtual Set<string> GetPredefinedAvailableTools() {
		Map<string, ExternalMergeTool> defTools = GetPredefinedTools(true);
		Set<string> availableTools = new LinkedHashSet<string>();
		foreach (Map.Entry<string, ExternalMergeTool> elem in defTools.EntrySet()) {
			if (elem.GetValue().IsAvailable()) {
				availableTools.Add(elem.GetKey());
			}
		}
		return availableTools;
	}

	/*
	 * Get user defined tools
	 *
	 * @return the user defined tools
	 */
	public virtual Map<string, ExternalMergeTool> GetUserDefinedTools() {
		return Collections.UnmodifiableMap<string, ExternalMergeTool>(userDefinedTools);
	}

	/*
	 * Get predefined tools map.
	 *
	 * @param checkAvailability
	 *            true: for checking if tools can be executed; ATTENTION: this
	 *            check took some time, do not execute often (store the map for
	 *            other actions); false: availability is NOT checked:
	 *            isAvailable() returns default false is this case!
	 * @return the predefined tools with optionally checked availability (long
	 *         running operation)
	 */
	public virtual Map<string, ExternalMergeTool> GetPredefinedTools(bool checkAvailability) {
		if (checkAvailability) {
			foreach (ExternalMergeTool tool in predefinedTools.Values()) {
				PreDefinedMergeTool predefTool = (PreDefinedMergeTool)tool;
				predefTool.SetAvailable(ExternalToolUtils.IsToolAvailable(fs, gitDir, workTree, predefTool.GetPath()));
			}
		}
		return Collections.UnmodifiableMap<string, ExternalMergeTool>(predefinedTools);
	}

	/*
	 * Get first available tool name.
	 *
	 * @return the name of first available predefined tool or null
	 */
	public virtual string GetFirstAvailableTool() {
		string name = null;
		foreach (ExternalMergeTool tool in predefinedTools.Values()) {
			if (ExternalToolUtils.IsToolAvailable(fs, gitDir, workTree, tool.GetPath())) {
				name = tool.GetName();
				break;
			}
		}
		return name;
	}

	/*
	 * Is interactive merge (prompt enabled) ?
	 *
	 * @return is interactive (config prompt enabled) ?
	 */
	public virtual bool IsInteractive() {
		return config.IsPrompt();
	}

	/*
	 * Get the default (gui-)tool name.
	 *
	 * @param gui
	 *            use the diff.guitool setting ?
	 * @return the default tool name
	 */
	public virtual string GetDefaultToolName(bool gui) {
		return gui ? config.GetDefaultGuiToolName() : config.GetDefaultToolName();
	}

	private ExternalMergeTool GetTool(string name) {
		ExternalMergeTool tool = userDefinedTools.Get(name);
		if (tool == null) {
			tool = predefinedTools.Get(name);
		}
		return tool;
	}

	private void KeepBackupFile(string mergedFilePath, FileElement backup) {
		if (config.IsKeepBackup()) {
			Path backupPath = backup.GetFile().ToPath();
			Files.Move(backupPath, backupPath.ResolveSibling(Paths.Get(mergedFilePath).GetFileName() + ".orig"), StandardCopyOption.REPLACE_EXISTING);
		}
	}

	private Map<string, ExternalMergeTool> SetupPredefinedTools() {
		Map<string, ExternalMergeTool> tools = new TreeMap<string, ExternalMergeTool>();
		foreach (CommandLineMergeTool tool in CommandLineMergeTool.Values()) {
			tools.Put(tool.Name(), new PreDefinedMergeTool(tool));
		}
		return tools;
	}

	private Map<string, ExternalMergeTool> SetupUserDefinedTools(Map<string, ExternalMergeTool> predefTools) {
		Map<string, ExternalMergeTool> tools = new TreeMap<string, ExternalMergeTool>();
		Map<string, ExternalMergeTool> userTools = config.GetTools();
		foreach (string name in userTools.KeySet()) {
			ExternalMergeTool userTool = userTools.Get(name);
			// if mergetool.<name>.cmd is defined we have user defined tool
			if (userTool.GetCommand() != null) {
				tools.Put(name, userTool);
			}
			else if (userTool.GetPath() != null) {
				// if mergetool.<name>.path is defined we just overload the path
				// of predefined tool
				PreDefinedMergeTool predefTool = (PreDefinedMergeTool)predefTools.Get(name);
				if (predefTool != null) {
					predefTool.SetPath(userTool.GetPath());
					if (userTool.GetTrustExitCode() != BooleanTriState.UNSET) {
						predefTool.SetTrustExitCode(userTool.GetTrustExitCode());
					}
				}
			}
		}
		return tools;
	}
}
