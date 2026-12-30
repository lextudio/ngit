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
 * Manages diff tools.
 */
public class DiffTools {
	private readonly FS fs;

	private readonly File gitDir;

	private readonly File workTree;

	private readonly DiffToolConfig config;

	private readonly Repository repo;

	private readonly Map<string, ExternalDiffTool> predefinedTools;

	private readonly Map<string, ExternalDiffTool> userDefinedTools;

	/*
	 * Creates the external diff-tools manager for given repository.
	 *
	 * @param repo
	 *            the repository
	 */
	public DiffTools(Repository repo) : this(repo, repo.GetConfig()) {
	}

	/*
	 * Creates the external merge-tools manager for given configuration.
	 *
	 * @param config
	 *            the git configuration
	 */
	public DiffTools(StoredConfig config) : this(null, config) {
	}

	private DiffTools(Repository repo, StoredConfig config) {
		this.repo = repo;
		this.config = config.Get<DiffToolConfig>(DiffToolConfig.KEY);
		this.gitDir = repo == null ? null : repo.GetDirectory();
		this.fs = repo == null ? FS.DETECTED : repo.GetFS();
		this.workTree = repo == null ? null : repo.GetWorkTree();
		predefinedTools = SetupPredefinedTools();
		userDefinedTools = SetupUserDefinedTools(predefinedTools);
	}

	/*
	 * Compare two versions of a file.
	 *
	 * @param localFile
	 *            The local/left version of the file.
	 * @param remoteFile
	 *            The remote/right version of the file.
	 * @param toolName
	 *            Optionally the name of the tool to use. If not given the
	 *            default tool will be used.
	 * @param prompt
	 *            Optionally a flag whether to prompt the user before compare.
	 *            If not given the default will be used.
	 * @param gui
	 *            A flag whether to prefer a gui tool.
	 * @param trustExitCode
	 *            Optionally a flag whether to trust the exit code of the tool.
	 *            If not given the default will be used.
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
	public virtual Optional<FS.ExecutionResult> Compare(FileElement localFile, FileElement remoteFile, Optional<string> toolName, BooleanTriState prompt, bool gui, BooleanTriState trustExitCode, PromptContinueHandler promptHandler, InformNoToolHandler noToolHandler) {
		string toolNameToUse;
		if (toolName == null) {
			throw new ToolException(JGitText.Get().diffToolNullError);
		}
		if (toolName.IsPresent()) {
			toolNameToUse = toolName.Get();
		}
		else {
			toolNameToUse = GetDefaultToolName(gui);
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
		bool trust;
		if (trustExitCode != BooleanTriState.UNSET) {
			trust = trustExitCode == BooleanTriState.TRUE;
		}
		else {
			trust = config.IsTrustExitCode();
		}
		ExternalDiffTool tool = GetTool(toolNameToUse);
		if (tool == null) {
			throw new ToolException("External diff tool is not defined: " + toolNameToUse);
			//$NON-NLS-1$
		}
		return Optional.Of<FS.ExecutionResult>(Compare(localFile, remoteFile, tool, trust));
	}

	/*
	 * Compare two versions of a file.
	 *
	 * @param localFile
	 *            the local file element
	 * @param remoteFile
	 *            the remote file element
	 * @param tool
	 *            the selected tool
	 * @param trustExitCode
	 *            the "trust exit code" option
	 * @return the execution result from tool
	 * @throws ToolException
	 *             when the tool fails
	 */
	public virtual FS.ExecutionResult Compare(FileElement localFile, FileElement remoteFile, ExternalDiffTool tool, bool trustExitCode) {
		try {
			if (tool == null) {
				throw new ToolException(JGitText.Get().diffToolNotSpecifiedInGitAttributesError);
			}
			// prepare the command (replace the file paths)
			string command = ExternalToolUtils.PrepareCommand(tool.GetCommand(), localFile, remoteFile, null, null);
			// prepare the environment
			Map<string, string> env = ExternalToolUtils.PrepareEnvironment(gitDir, localFile, remoteFile, null, null);
			// execute the tool
			CommandExecutor cmdExec = new CommandExecutor(fs, trustExitCode);
			return cmdExec.Run(command, workTree, env);
		}
		catch (System.IO.IOException e) {
			throw new ToolException(e);
		}
		catch (System.Threading.ThreadInterruptedException e) {
			throw new ToolException(e);
		}
		finally {
			localFile.CleanTemporaries();
			remoteFile.CleanTemporaries();
		}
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
	 * Get predefined tool names.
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
	 * Provides {@link Optional} with the name of an external diff tool if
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
	 *             when the tool failed
	 */
	public virtual Optional<string> GetExternalToolFromAttributes(string path) {
		return ExternalToolUtils.GetExternalToolFromAttributes(repo, path, ExternalToolUtils.KEY_DIFF_TOOL);
	}

	/*
	 * Checks the availability of the predefined tools in the system.
	 *
	 * @return set of predefined available tools
	 */
	public virtual Set<string> GetPredefinedAvailableTools() {
		Map<string, ExternalDiffTool> defTools = GetPredefinedTools(true);
		Set<string> availableTools = new LinkedHashSet<string>();
		foreach (Map.Entry<string, ExternalDiffTool> elem in defTools.EntrySet()) {
			if (elem.GetValue().IsAvailable()) {
				availableTools.Add(elem.GetKey());
			}
		}
		return availableTools;
	}

	/*
	 * Get user defined tools map.
	 *
	 * @return the user defined tools
	 */
	public virtual Map<string, ExternalDiffTool> GetUserDefinedTools() {
		return Collections.UnmodifiableMap<string, ExternalDiffTool>(userDefinedTools);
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
	public virtual Map<string, ExternalDiffTool> GetPredefinedTools(bool checkAvailability) {
		if (checkAvailability) {
			foreach (ExternalDiffTool tool in predefinedTools.Values()) {
				PreDefinedDiffTool predefTool = (PreDefinedDiffTool)tool;
				predefTool.SetAvailable(ExternalToolUtils.IsToolAvailable(fs, gitDir, workTree, predefTool.GetPath()));
			}
		}
		return Collections.UnmodifiableMap<string, ExternalDiffTool>(predefinedTools);
	}

	/*
	 * Get first available tool name.
	 *
	 * @return the name of first available predefined tool or null
	 */
	public virtual string GetFirstAvailableTool() {
		foreach (ExternalDiffTool tool in predefinedTools.Values()) {
			if (ExternalToolUtils.IsToolAvailable(fs, gitDir, workTree, tool.GetPath())) {
				return tool.GetName();
			}
		}
		return null;
	}

	/*
	 * Get default (gui-)tool name.
	 *
	 * @param gui
	 *            use the diff.guitool setting ?
	 * @return the default tool name
	 */
	public virtual string GetDefaultToolName(bool gui) {
		string guiToolName;
		if (gui) {
			guiToolName = config.GetDefaultGuiToolName();
			if (guiToolName != null) {
				return guiToolName;
			}
		}
		return config.GetDefaultToolName();
	}

	/*
	 * Is interactive diff (prompt enabled) ?
	 *
	 * @return is interactive (config prompt enabled) ?
	 */
	public virtual bool IsInteractive() {
		return config.IsPrompt();
	}

	private ExternalDiffTool GetTool(string name) {
		ExternalDiffTool tool = userDefinedTools.Get(name);
		if (tool == null) {
			tool = predefinedTools.Get(name);
		}
		return tool;
	}

	private static Map<string, ExternalDiffTool> SetupPredefinedTools() {
		Map<string, ExternalDiffTool> tools = new TreeMap<string, ExternalDiffTool>();
		foreach (CommandLineDiffTool tool in CommandLineDiffTool.Values()) {
			tools.Put(tool.Name(), new PreDefinedDiffTool(tool));
		}
		return tools;
	}

	private Map<string, ExternalDiffTool> SetupUserDefinedTools(Map<string, ExternalDiffTool> predefTools) {
		Map<string, ExternalDiffTool> tools = new TreeMap<string, ExternalDiffTool>();
		Map<string, ExternalDiffTool> userTools = config.GetTools();
		foreach (string name in userTools.KeySet()) {
			ExternalDiffTool userTool = userTools.Get(name);
			// if difftool.<name>.cmd is defined we have user defined tool
			if (userTool.GetCommand() != null) {
				tools.Put(name, userTool);
			}
			else if (userTool.GetPath() != null) {
				// if difftool.<name>.path is defined we just overload the path
				// of predefined tool
				PreDefinedDiffTool predefTool = (PreDefinedDiffTool)predefTools.Get(name);
				if (predefTool != null) {
					predefTool.SetPath(userTool.GetPath());
				}
			}
		}
		return tools;
	}
}
