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

/// <summary>
/// The <c>prepare-commit-msg</c> hook implementation. This hook is run
/// after the default commit message has been prepared and before the editor is
/// started (or, in JGit, before the commit-msg hook). It can modify the commit
/// message file and can abort the commit by exiting non-zero.
/// </summary>
/// <remarks>
/// The hook receives two arguments: the path to the COMMIT_EDITMSG file relative
/// to the work tree (absolute if it is outside the work tree) and the source of
/// the message (see <see cref="PrepareCommitMsgHook.MessageSource"/>; omitted if there is none).
/// </remarks>
public class PrepareCommitMsgHook : GitHook<string> {
	/// <summary>Constant indicating the name of the prepare-commit-msg hook.</summary>
	[Sharpen.JavaName("NAME")] public const string Name = "prepare-commit-msg";

	//$NON-NLS-1$
	/// <summary>The source of the commit message passed to the hook.</summary>
	public class MessageSource : Sharpen.Enum {
		/// <summary>The message was given explicitly.</summary>
		[Sharpen.JavaName("MESSAGE")] public static readonly MessageSource Message = (MessageSource)new MessageSource("message").Init("MESSAGE", 0);

		//$NON-NLS-1$
		/// <summary>The commit concludes a merge.</summary>
		[Sharpen.JavaName("MERGE")] public static readonly MessageSource Merge = (MessageSource)new MessageSource("merge").Init("MERGE", 1);

		//$NON-NLS-1$
		/// <summary>The message stems from a squash.</summary>
		[Sharpen.JavaName("SQUASH")] public static readonly MessageSource Squash = (MessageSource)new MessageSource("squash").Init("SQUASH", 2);

		private static readonly MessageSource[] values_ = { Message, Merge, Squash };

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

		/// <summary>The argument value passed to the hook script</summary>
		/// <value>the argument value passed to the hook script</value>
		internal virtual string Value => value;
	}

	private string commitMessage;

	private PrepareCommitMsgHook.MessageSource messageSource;

	/// <summary>Constructor for PrepareCommitMsgHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <param name="errorStream">
	/// The error stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.err</c>.
	/// </param>
	protected internal PrepareCommitMsgHook(global::NGit.Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override string Call() {
		if (commitMessage == null) {
			throw new System.InvalidOperationException();
		}
		if (CommitEditMessageFilePath != null) {
			Repository.WriteCommitEditMsg(commitMessage);
			DoRun();
			commitMessage = Repository.ReadCommitEditMsg();
		}
		return commitMessage;
	}

	public override string HookName => Name;

	protected internal override string[] Parameters {
		get {
			List<string> @params = new ArrayList<string>(2);
			@params.Add(CommitEditMessageFilePath);
			if (messageSource != null) {
				@params.Add(messageSource.Value);
			}
			return @params.ToArray<string>(new string[0]);
		}
	}

	private string CommitEditMessageFilePath => GitHook.GetCommitEditMessageFilePath(Repository);

	/// <summary>
	/// It is mandatory to call this method with a non-null value before actually
	/// calling the hook.
	/// </summary>
	/// <param name="commitMessage">The commit message before the hook has run.</param>
	/// <returns><c>this</c> for convenience.</returns>
	public virtual PrepareCommitMsgHook SetCommitMessage(string commitMessage) {
		this.commitMessage = commitMessage;
		return this;
	}

	/// <summary>Set the source of the commit message.</summary>
	/// <param name="messageSource">the source of the message; may be <c>null</c></param>
	/// <returns><c>this</c> for convenience.</returns>
	public virtual PrepareCommitMsgHook SetMessageSource(PrepareCommitMsgHook.MessageSource messageSource) {
		this.messageSource = messageSource;
		return this;
	}
}
