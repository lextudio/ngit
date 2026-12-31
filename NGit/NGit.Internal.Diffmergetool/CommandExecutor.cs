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
using FS = NGit.Util.FS;
using FS_POSIX = NGit.Util.FS_POSIX;
using FS_Win32 = NGit.Util.FS_Win32;
using FS_Win32_Cygwin = NGit.Util.FS_Win32_Cygwin;
using NoWorkTreeException = NGit.Errors.NoWorkTreeException;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/// <summary>Runs a command with help of FS.</summary>
public class CommandExecutor {
	private FS fs;

	private bool checkExitCode;

	private File commandFile;

	private bool useMsys2;

	/// <param name="fs">the file system</param>
	/// <param name="checkExitCode">should the exit code be checked for errors ?</param>
	public CommandExecutor(FS fs, bool checkExitCode) {
		this.fs = fs;
		this.checkExitCode = checkExitCode;
	}

	/// <summary>Run command</summary>
	/// <param name="command">the command string</param>
	/// <param name="workingDir">the working directory</param>
	/// <param name="env">the environment</param>
	/// <returns>the execution result</returns>
	/// <exception cref="ToolException">if a tool raised an error</exception>
	/// <exception cref="System.Threading.ThreadInterruptedException">if thread was interrupted</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual FS.ExecutionResult Run(string command, File workingDir, Map<string, string> env) {
		string[] commandArray = CreateCommandArray(command);
		try {
			ProcessBuilder pb = fs.RunInShell(commandArray[0], Arrays.CopyOfRange<string>(commandArray, 1, commandArray.Length));
			pb.Directory(workingDir);
			Map<string, string> envp = pb.Environment();
			if (env != null) {
				envp.PutAll(env);
			}
			FS.ExecutionResult result = fs.Execute(pb, null);
			int rc = result.Rc;
			if (rc != 0) {
				bool execError = IsCommandExecutionError(rc);
				if (checkExitCode || execError) {
					throw new ToolException("JGit: tool execution return code: " + rc + "\n" + "checkExitCode: " + Strings.Of(checkExitCode) + "\n" + "execError: " + Strings.Of(execError) + "\n" + "stderr: \n" + Strings.New(result.Stderr.ToByteArray(), SystemReader.GetInstance().DefaultCharset), result, execError);
				}
			}
			return result;
		}
		finally {
			DeleteCommandArray();
		}
	}

	/// <summary>Check whether executable file is available</summary>
	/// <param name="path">the executable path</param>
	/// <param name="workingDir">the working directory</param>
	/// <param name="env">the environment</param>
	/// <returns>the execution result</returns>
	/// <exception cref="ToolException">if a tool raised an error</exception>
	/// <exception cref="System.Threading.ThreadInterruptedException">if thread was interrupted</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual bool CheckExecutable(string path, File workingDir, Map<string, string> env) {
		CheckUseMsys2(path);
		string command = null;
		if (fs is FS_Win32 && !useMsys2) {
			Path p = Paths.Get(path);
			// Win32 (and not cygwin or MSYS2) where accepts only command / exe
			// name as parameter
			// so check if exists and executable in this case
			if (p.IsAbsolute() && Files.IsExecutable(p)) {
				return true;
			}
			// try where command for all other cases
			command = "where " + ExternalToolUtils.QuotePath(path);
			//$NON-NLS-1$
		}
		else {
			command = "which " + ExternalToolUtils.QuotePath(path);
			//$NON-NLS-1$
		}
		bool available = true;
		try {
			FS.ExecutionResult rc = Run(command, workingDir, env);
			if (rc.Rc != 0) {
				available = false;
			}
		}
		catch (System.IO.IOException e) {
			// no op: is true to not hide possible tools from user
		}
		catch (System.Threading.ThreadInterruptedException e) {
			// no op: is true to not hide possible tools from user
		}
		catch (NoWorkTreeException e) {
			// no op: is true to not hide possible tools from user
		}
		catch (ToolException e) {
			// no op: is true to not hide possible tools from user
		}
		return available;
	}

	private void DeleteCommandArray() {
		DeleteCommandFile();
	}

	private string[] CreateCommandArray(string command) {
		string[] commandArray = null;
		CheckUseMsys2(command);
		CreateCommandFile(command);
		if (fs is FS_POSIX) {
			commandArray = new string[1];
			commandArray[0] = commandFile.GetCanonicalPath();
		}
		else if (fs is FS_Win32_Cygwin) {
			commandArray = new string[1];
			commandArray[0] = commandFile.GetCanonicalPath().Replace("\\", "/");
			//$NON-NLS-1$ //$NON-NLS-2$
		}
		else if (fs is FS_Win32) {
			if (useMsys2) {
				commandArray = new string[3];
				commandArray[0] = "bash.exe";
				//$NON-NLS-1$
				commandArray[1] = "-c";
				//$NON-NLS-1$
				commandArray[2] = commandFile.GetCanonicalPath().Replace("\\", "/");
				//$NON-NLS-1$
			}
			else {
				commandArray = new string[1];
				commandArray[0] = commandFile.GetCanonicalPath();
			}
		}
		else {
			throw new ToolException("JGit: file system not supported: " + fs.ToString());
			//$NON-NLS-1$
		}
		return commandArray;
	}

	private void CheckUseMsys2(string command) {
		useMsys2 = false;
		string useMsys2Str = JavaSystem.GetProperty("jgit.usemsys2bash");
		//$NON-NLS-1$
		if (!StringUtils.IsEmptyOrNull(useMsys2Str)) {
			if (useMsys2Str.EqualsIgnoreCase("auto")) {
				//$NON-NLS-1$
				useMsys2 = command.Contains(".sh");
				//$NON-NLS-1$
			}
			else {
				useMsys2 = Boolean.ParseBoolean(useMsys2Str);
			}
		}
	}

	private void CreateCommandFile(string command) {
		string fileExtension = null;
		if (useMsys2 || fs is FS_POSIX || fs is FS_Win32_Cygwin) {
			fileExtension = ".sh";
			//$NON-NLS-1$
		}
		else if (fs is FS_Win32) {
			fileExtension = ".cmd";
			//$NON-NLS-1$
			command = "@echo off" + JavaSystem.LineSeparator() + command + JavaSystem.LineSeparator() + "exit /B %ERRORLEVEL%";
			//$NON-NLS-1$
		}
		else {
			throw new ToolException("JGit: file system not supported: " + fs.ToString());
			//$NON-NLS-1$
		}
		commandFile = File.CreateTempFile(".__", "__jgit_tool" + fileExtension);
		//$NON-NLS-1$
		using (OutputStream outStream = new FileOutputStream(commandFile))
		{
			byte[] strToBytes = command.GetBytes(SystemReader.GetInstance().DefaultCharset);
			outStream.Write(strToBytes);
			outStream.Close();
		}
		commandFile.SetExecutable(true);
	}

	private void DeleteCommandFile() {
		if (commandFile != null && commandFile.Exists()) {
			commandFile.Delete();
		}
	}

	private bool IsCommandExecutionError(int rc) {
		if (useMsys2 || fs is FS_POSIX || fs is FS_Win32_Cygwin) {
			// 126: permission for executing command denied
			// 127: command not found
			if ((rc == 126) || (rc == 127)) {
				return true;
			}
		}
		else if (fs is FS_Win32) {
			// 9009, 0x2331: Program is not recognized as an internal or
			// external command, operable program or batch file. Indicates that
			// command, application name or path has been misspelled when
			// configuring the Action.
			if (rc == 9009) {
				return true;
			}
		}
		return false;
	}
}
