/*
 * Copyright (C) 2015 Obeo. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Hooks;

using Sharpen;
using AbortedByHookException = NGit.Api.Errors.AbortedByHookException;
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using ProcessResult = NGit.Util.ProcessResult;
using SystemReader = NGit.Util.SystemReader;
using TeeOutputStream = NGit.Util.Io.TeeOutputStream;

/// <summary>
/// Git can fire off custom scripts when certain important actions occur. These
/// custom scripts are called "hooks". There are two groups of hooks: client-side
/// (that run on local operations such as committing and merging), and
/// server-side (that run on network operations such as receiving pushed
/// commits). This is the abstract super-class of the different hook
/// implementations in JGit.
/// </summary>
/// <typeparam name="T">the return type which is expected from <c>call()</c></typeparam>
/// <seealso href="http://git-scm.com/book/en/v2/Customizing-Git-Git-Hooks"/>
public abstract class GitHook<T> : Callable<T> {
	internal readonly global::NGit.Repository repo;

	/// <summary>The output stream to be used by the hook.</summary>
	internal readonly global::Sharpen.OutputStream outputStream;

	/// <summary>The error stream to be used by the hook.</summary>
	internal readonly global::Sharpen.OutputStream errorStream;

	/// <summary>Constructor for GitHook.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <remarks>This constructor will use stderr for the error stream.</remarks>
	protected internal GitHook(global::NGit.Repository repo, global::Sharpen.OutputStream outputStream) : this(repo, outputStream, null) {
	}

	/// <summary>Constructor for GitHook</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <param name="errorStream">
	/// The error stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.err</c>.
	/// </param>
	protected internal GitHook(global::NGit.Repository repo, global::Sharpen.OutputStream outputStream, global::Sharpen.OutputStream errorStream) {
		this.repo = repo;
		this.outputStream = outputStream;
		this.errorStream = errorStream;
	}

	/// <summary>Run the hook.</summary>
	public abstract T Call();

	/// <summary>Get name of the hook</summary>
	/// <value>The name of the hook, which must not be <c>null</c>.</value>
	public abstract string HookName { get; }

	/// <summary>Get the repository</summary>
	/// <value>The repository.</value>
	protected internal virtual global::NGit.Repository Repository => repo;

	/// <summary>
	/// Override this method when needed to provide relevant parameters to the
	/// underlying hook script. The default implementation returns an empty
	/// array.
	/// </summary>
	/// <value>The parameters the hook receives.</value>
	protected internal virtual string[] Parameters => new string[0];

	/// <summary>
	/// Override to provide relevant arguments via stdin to the underlying hook
	/// script. The default implementation returns <c>null</c>.
	/// </summary>
	/// <value>The parameters the hook receives.</value>
	protected internal virtual string StdinArgs => null;

	/// <summary>Get output stream</summary>
	/// <value>
	/// The output stream the hook must use. Never <c>null</c>,
	///         <c>System.out</c> is returned by default.
	/// </value>
	protected internal virtual global::Sharpen.OutputStream OutputStream => outputStream == null ? JavaSystem.@out : outputStream;

	/// <summary>Get error stream</summary>
	/// <value>
	/// The error stream the hook must use. Never <c>null</c>,
	///         <c>System.err</c> is returned by default.
	/// </value>
	protected internal virtual global::Sharpen.OutputStream ErrorStream => errorStream == null ? JavaSystem.err : errorStream;

	/// <summary>Runs the hook, without performing any validity checks.</summary>
	/// <exception cref="AbortedByHookException">If the underlying hook script exited with non-zero.</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal virtual void DoRun() {
		ByteArrayOutputStream errorByteArray = new ByteArrayOutputStream();
		TeeOutputStream stderrStream = new TeeOutputStream(errorByteArray, ErrorStream);
		global::NGit.Repository repository = Repository;
		FS fs = repository.FS;
		if (fs == null) {
			fs = FS.DETECTED;
		}
		ProcessResult result = fs.RunHookIfPresent(repository, HookName, Parameters, OutputStream, stderrStream, StdinArgs);
		if (result.IsExecutedWithError) {
			HandleError(Strings.New(errorByteArray.ToByteArray(), SystemReader.GetInstance().DefaultCharset), result);
		}
	}

	/// <summary>
	/// Process that the hook exited with an error. This default implementation
	/// throws an <see cref="AbortedByHookException"/>. Hooks which need a different
	/// behavior can overwrite this method.
	/// </summary>
	/// <param name="message">error message</param>
	/// <param name="result">The process result of the hook</param>
	/// <exception cref="AbortedByHookException">When the hook should be aborted</exception>
	protected internal virtual void HandleError(string message, ProcessResult result) {
		throw new AbortedByHookException(message, HookName, result.ExitCode);
	}

	/// <summary>
	/// Check whether a 'native' (i.e. script) hook is installed in the
	/// repository.
	/// </summary>
	/// <value>whether a native hook script is installed in the repository.</value>
	public virtual bool IsNativeHookPresent {
		get {
			FS fs = Repository.FS;
			if (fs == null) {
				fs = FS.DETECTED;
			}
			return fs.FindHook(Repository, HookName) != null;
		}
	}
}

public static class GitHook {
	/// <summary>
	/// Determines the path of the COMMIT_EDITMSG file to pass to a hook. Like
	/// native git, the path is relative to the work tree if the file is inside
	/// it, and absolute otherwise, e.g. in a linked worktree or with a separate
	/// git directory.
	/// </summary>
	/// <param name="repository">the repository</param>
	/// <returns>
	/// the path, using '/' as separator, or <c>null</c> if the
	///         repository has no git directory or is bare
	/// </returns>
	internal static string GetCommitEditMessageFilePath(global::NGit.Repository repository) {
		File gitDir = repository.CommonDirectory;
		if (gitDir == null || repository.IsBare) {
			return null;
		}
		File file = new File(gitDir, Constants.COMMIT_EDITMSG);
		string path = global::NGit.Repository.StripWorkDir(repository.WorkTree, file);
		if (path.IsEmpty()) {
			path = file.GetAbsolutePath().Replace(File.separatorChar, '/');
		}
		return path;
	}
}
