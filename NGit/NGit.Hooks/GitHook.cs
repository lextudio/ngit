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
using Repository = NGit.Repository;
using SystemReader = NGit.Util.SystemReader;
using TeeOutputStream = NGit.Util.Io.TeeOutputStream;

/*
 * Git can fire off custom scripts when certain important actions occur. These
 * custom scripts are called "hooks". There are two groups of hooks: client-side
 * (that run on local operations such as committing and merging), and
 * server-side (that run on network operations such as receiving pushed
 * commits). This is the abstract super-class of the different hook
 * implementations in JGit.
 *
 * @param <T>
 *            the return type which is expected from {@link #call()}
 * @see <a href="http://git-scm.com/book/en/v2/Customizing-Git-Git-Hooks">Git
 *      Hooks on the git-scm official site</a>
 * @since 5.11
 */
public abstract class GitHook<T> : Callable<T> {
	internal readonly Repository repo;

	/*
	 * The output stream to be used by the hook.
	 */
	internal readonly OutputStream outputStream;

	/*
	 * The error stream to be used by the hook.
	 */
	internal readonly OutputStream errorStream;

	/*
	 * Constructor for GitHook.
	 * <p>
	 * This constructor will use stderr for the error stream.
	 * </p>
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.out}.
	 */
	protected internal GitHook(Repository repo, OutputStream outputStream) : this(repo, outputStream, null) {
	}

	/*
	 * Constructor for GitHook
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.out}.
	 * @param errorStream
	 *            The error stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.err}.
	 */
	protected internal GitHook(Repository repo, OutputStream outputStream, OutputStream errorStream) {
		this.repo = repo;
		this.outputStream = outputStream;
		this.errorStream = errorStream;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Run the hook.
	 */
	public abstract T Call();

	/*
	 * Get name of the hook
	 *
	 * @return The name of the hook, which must not be {@code null}.
	 */
	public abstract string GetHookName();

	/*
	 * Get the repository
	 *
	 * @return The repository.
	 */
	protected internal virtual Repository GetRepository() {
		return repo;
	}

	/*
	 * Override this method when needed to provide relevant parameters to the
	 * underlying hook script. The default implementation returns an empty
	 * array.
	 *
	 * @return The parameters the hook receives.
	 */
	protected internal virtual string[] GetParameters() {
		return new string[0];
	}

	/*
	 * Override to provide relevant arguments via stdin to the underlying hook
	 * script. The default implementation returns {@code null}.
	 *
	 * @return The parameters the hook receives.
	 */
	protected internal virtual string GetStdinArgs() {
		return null;
	}

	/*
	 * Get output stream
	 *
	 * @return The output stream the hook must use. Never {@code null},
	 *         {@code System.out} is returned by default.
	 */
	protected internal virtual OutputStream GetOutputStream() {
		return outputStream == null ? JavaSystem.@out : outputStream;
	}

	/*
	 * Get error stream
	 *
	 * @return The error stream the hook must use. Never {@code null},
	 *         {@code System.err} is returned by default.
	 */
	protected internal virtual OutputStream GetErrorStream() {
		return errorStream == null ? JavaSystem.err : errorStream;
	}

	/*
	 * Runs the hook, without performing any validity checks.
	 *
	 * @throws org.eclipse.jgit.api.errors.AbortedByHookException
	 *             If the underlying hook script exited with non-zero.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	protected internal virtual void DoRun() {
		ByteArrayOutputStream errorByteArray = new ByteArrayOutputStream();
		TeeOutputStream stderrStream = new TeeOutputStream(errorByteArray, GetErrorStream());
		Repository repository = GetRepository();
		FS fs = repository.GetFS();
		if (fs == null) {
			fs = FS.DETECTED;
		}
		ProcessResult result = fs.RunHookIfPresent(repository, GetHookName(), GetParameters(), GetOutputStream(), stderrStream, GetStdinArgs());
		if (result.IsExecutedWithError()) {
			HandleError(Strings.New(errorByteArray.ToByteArray(), SystemReader.GetInstance().GetDefaultCharset()), result);
		}
	}

	/*
	 * Process that the hook exited with an error. This default implementation
	 * throws an {@link AbortedByHookException }. Hooks which need a different
	 * behavior can overwrite this method.
	 *
	 * @param message
	 *            error message
	 * @param result
	 *            The process result of the hook
	 * @throws AbortedByHookException
	 *             When the hook should be aborted
	 * @since 5.11
	 */
	protected internal virtual void HandleError(string message, ProcessResult result) {
		throw new AbortedByHookException(message, GetHookName(), result.GetExitCode());
	}

	/*
	 * Check whether a 'native' (i.e. script) hook is installed in the
	 * repository.
	 *
	 * @return whether a native hook script is installed in the repository.
	 * @since 4.11
	 */
	public virtual bool IsNativeHookPresent() {
		FS fs = GetRepository().GetFS();
		if (fs == null) {
			fs = FS.DETECTED;
		}
		return fs.FindHook(GetRepository(), GetHookName()) != null;
	}
}

public static class GitHook {
	/*
	 * Determines the path of the COMMIT_EDITMSG file to pass to a hook. Like
	 * native git, the path is relative to the work tree if the file is inside
	 * it, and absolute otherwise, e.g. in a linked worktree or with a separate
	 * git directory.
	 *
	 * @param repository
	 *            the repository
	 * @return the path, using '/' as separator, or {@code null} if the
	 *         repository has no git directory or is bare
	 */
	internal static string GetCommitEditMessageFilePath(Repository repository) {
		File gitDir = repository.GetCommonDirectory();
		if (gitDir == null || repository.IsBare()) {
			return null;
		}
		File file = new File(gitDir, Constants.COMMIT_EDITMSG);
		string path = Repository.StripWorkDir(repository.GetWorkTree(), file);
		if (path.IsEmpty()) {
			path = file.GetAbsolutePath().Replace(File.separatorChar, '/');
		}
		return path;
	}
}
