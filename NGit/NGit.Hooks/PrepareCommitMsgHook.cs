/*
 * Copyright (c) 2026 Vector Informatik GmbH and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Hooks;

using Sharpen;
using Repository = NGit.Repository;

/*
 * The <code>prepare-commit-msg</code> hook implementation. This hook is run
 * after the default commit message has been prepared and before the editor is
 * started (or, in JGit, before the commit-msg hook). It can modify the commit
 * message file and can abort the commit by exiting non-zero.
 * <p>
 * The hook receives two arguments: the path to the COMMIT_EDITMSG file relative
 * to the work tree (absolute if it is outside the work tree) and the source of
 * the message (see {@link MessageSource}; omitted if there is none).
 *
 * @since 8.1
 */
public class PrepareCommitMsgHook : GitHook<string> {
	/*
	 * Constant indicating the name of the prepare-commit-msg hook.
	 */
	public const string NAME = "prepare-commit-msg";

	//$NON-NLS-1$
	/*
	 * The source of the commit message passed to the hook.
	 */
	public class MessageSource : Sharpen.Enum {
		/* The message was given explicitly. */
		public static readonly MessageSource MESSAGE = (MessageSource)new MessageSource("message").Init("MESSAGE", 0);

		//$NON-NLS-1$
		/* The commit concludes a merge. */
		public static readonly MessageSource MERGE = (MessageSource)new MessageSource("merge").Init("MERGE", 1);

		//$NON-NLS-1$
		/* The message stems from a squash. */
		public static readonly MessageSource SQUASH = (MessageSource)new MessageSource("squash").Init("SQUASH", 2);

		private static readonly MessageSource[] values_ = { MESSAGE, MERGE, SQUASH };

		public static MessageSource[] Values() {
			return (MessageSource[])values_.Clone();
		}

		public static MessageSource ValueOf(string name) {
			return (MessageSource)Sharpen.Enum.ValueOf(typeof(MessageSource), name);
		}

		//$NON-NLS-1$
		internal readonly string value;

		internal MessageSource(string value) {
			this.value = value;
		}

		/*
		 * @return the argument value passed to the hook script
		 */
		internal virtual string GetValue() {
			return value;
		}
	}

	private string commitMessage;

	private PrepareCommitMsgHook.MessageSource messageSource;

	/*
	 * Constructor for PrepareCommitMsgHook
	 *
	 * @param repo
	 *            The repository
	 * @param outputStream
	 *            The output stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.out}.
	 * @param errorStream
	 *            The error stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.err}.
	 */
	protected internal PrepareCommitMsgHook(Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override string Call() {
		if (commitMessage == null) {
			throw new System.InvalidOperationException();
		}
		if (GetCommitEditMessageFilePath() != null) {
			GetRepository().WriteCommitEditMsg(commitMessage);
			DoRun();
			commitMessage = GetRepository().ReadCommitEditMsg();
		}
		return commitMessage;
	}

	public override string GetHookName() {
		return NAME;
	}

	protected internal override string[] GetParameters() {
		List<string> @params = new ArrayList<string>(2);
		@params.Add(GetCommitEditMessageFilePath());
		if (messageSource != null) {
			@params.Add(messageSource.GetValue());
		}
		return @params.ToArray<string>(new string[0]);
	}

	private string GetCommitEditMessageFilePath() {
		return GitHook.GetCommitEditMessageFilePath(GetRepository());
	}

	/*
	 * It is mandatory to call this method with a non-null value before actually
	 * calling the hook.
	 *
	 * @param commitMessage
	 *            The commit message before the hook has run.
	 * @return {@code this} for convenience.
	 */
	public virtual PrepareCommitMsgHook SetCommitMessage(string commitMessage) {
		this.commitMessage = commitMessage;
		return this;
	}

	/*
	 * Set the source of the commit message.
	 *
	 * @param messageSource
	 *            the source of the message; may be {@code null}
	 * @return {@code this} for convenience.
	 */
	public virtual PrepareCommitMsgHook SetMessageSource(PrepareCommitMsgHook.MessageSource messageSource) {
		this.messageSource = messageSource;
		return this;
	}
}
