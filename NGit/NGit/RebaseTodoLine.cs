/*
 * Copyright (C) 2013, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using IllegalTodoFileModification = NGit.Errors.IllegalTodoFileModification;
using JGitText = NGit.Internal.JGitText;

/// <summary>Describes a single line in a file formatted like the git-rebase-todo file.</summary>
public class RebaseTodoLine {
	/// <summary>Describes rebase actions</summary>
	public class Action : Sharpen.Enum {
		/// <summary>Use commit</summary>
		[Sharpen.JavaName("PICK")] public static readonly Action Pick = (Action)new Action("pick", "p").Init("PICK", 0);

		/// <summary>Use commit, but edit the commit message</summary>
		[Sharpen.JavaName("REWORD")] public static readonly Action Reword = (Action)new Action("reword", "r").Init("REWORD", 1);

		/// <summary>Use commit, but stop for amending</summary>
		[Sharpen.JavaName("EDIT")] public static readonly Action Edit = (Action)new Action("edit", "e").Init("EDIT", 2);

		/// <summary>Use commit, but meld into previous commit</summary>
		[Sharpen.JavaName("SQUASH")] public static readonly Action Squash = (Action)new Action("squash", "s").Init("SQUASH", 3);

		/// <summary>like "squash", but discard this commit's log message</summary>
		[Sharpen.JavaName("FIXUP")] public static readonly Action Fixup = (Action)new Action("fixup", "f").Init("FIXUP", 4);

		/// <summary>
		/// A comment in the file. Also blank lines (or lines containing only
		/// whitespaces) are reported as comments
		/// </summary>
		[Sharpen.JavaName("COMMENT")] public static readonly Action Comment = (Action)new Action("comment", "#").Init("COMMENT", 5);

		private static readonly Action[] values_ = { Pick, Reword, Edit, Squash, Fixup, Comment };

		public static Action[] Values() {
			return (Action[])values_.Clone();
		}

		public static Action ValueOf(string name) {
			return (Action)Sharpen.Enum.ValueOf(typeof(Action), name);
		}

		internal readonly string token;

		internal readonly string shortToken;

		internal Action(string token, string shortToken) {
			this.token = token;
			this.shortToken = shortToken;
		}

		/// <summary>Get full action token name</summary>
		/// <returns>full action token name</returns>
		public virtual string ToToken() {
			return this.token;
		}

		public override string ToString() {
			return "Action[" + token + "]";
		}

		/// <summary>Parse a token</summary>
		/// <param name="token">token to parse</param>
		/// <returns>the Action</returns>
		public static RebaseTodoLine.Action Parse(string token) {
			foreach (RebaseTodoLine.Action action in Values()) {
				if (action.token.Equals(token) || action.shortToken.Equals(token)) {
					return action;
				}
			}
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().unknownOrUnsupportedCommand, token, Values()));
		}
	}

	internal RebaseTodoLine.Action action;

	internal readonly AbbreviatedObjectId commit;

	internal string shortMessage;

	internal string comment;

	/// <summary>Create a new comment line</summary>
	/// <param name="newComment">the new comment</param>
	public RebaseTodoLine(string newComment) {
		this.action = RebaseTodoLine.Action.Comment;
		Comment = newComment;
		this.commit = null;
		this.shortMessage = null;
	}

	/// <summary>Create a new non-comment line</summary>
	/// <param name="action">a <see cref="RebaseTodoLine.Action"/> object.</param>
	/// <param name="commit">a <see cref="AbbreviatedObjectId"/> object.</param>
	/// <param name="shortMessage">a <c>java.lang.String</c> object.</param>
	public RebaseTodoLine(RebaseTodoLine.Action action, AbbreviatedObjectId commit, string shortMessage) {
		this.action = action;
		this.commit = commit;
		this.shortMessage = shortMessage;
		this.comment = null;
	}

	/// <summary>Get rebase action type</summary>
	/// <returns>rebase action type</returns>
	public virtual RebaseTodoLine.Action GetAction() {
		return action;
	}

	/// <summary>
	/// Set the action. It's not allowed to set a non-comment action on a line
	/// which was a comment line before. But you are allowed to set the comment
	/// action on a non-comment line and afterwards change the action back to
	/// non-comment.
	/// </summary>
	/// <param name="newAction">a <see cref="RebaseTodoLine.Action"/> object.</param>
	/// <exception cref="IllegalTodoFileModification">
	/// on attempt to set a non-comment action on a line which was a
	///             comment line before.
	/// </exception>
	public virtual void SetAction(RebaseTodoLine.Action newAction) {
		if (!RebaseTodoLine.Action.Comment.Equals(action) && RebaseTodoLine.Action.Comment.Equals(newAction)) {
			// transforming from non-comment to comment
			if (comment == null) {
				comment = "# " + action.token + " " + ((commit == null) ? "null" : commit.Name()) + " " + ((shortMessage == null) ? "null" : shortMessage);
			}
			//$NON-NLS-1$
		}
		else if (RebaseTodoLine.Action.Comment.Equals(action) && !RebaseTodoLine.Action.Comment.Equals(newAction)) {
			// transforming from comment to non-comment
			if (commit == null) {
				throw new IllegalTodoFileModification(MessageFormat.Format(JGitText.Get().cannotChangeActionOnComment, action, newAction));
			}
		}
		this.action = newAction;
	}

	/// <summary>Get a comment</summary>
	/// <value>
	/// a comment. If the line is a comment line then the comment is
	///         returned. Lines starting with # or blank lines or lines
	///         containing only spaces and tabs are considered as comment lines.
	///         The complete line is returned (e.g. including the '#')
	/// </value>
	public virtual string Comment {
		get {
			return comment;
		}
		set {
			if (value == null) {
				this.comment = null;
				return;
			}
			if (value.Contains("\n") || value.Contains("\r")) {
				throw CreateInvalidCommentException(value);
			}
			if (value.TrimAscii().Length == 0 || value.StartsWithOrdinal("#")) {
				//$NON-NLS-1$
				this.comment = value;
				return;
			}
			throw CreateInvalidCommentException(value);
		}
	}

	private static System.ArgumentException CreateInvalidCommentException(string newComment) {
		return new System.ArgumentException(MessageFormat.Format(JGitText.Get().argumentIsNotAValidCommentString, newComment));
	}

	/// <summary>Get abbreviated commit SHA-1 of commit that action will be performed on</summary>
	/// <value>
	/// abbreviated commit SHA-1 of commit that action will be performed
	///         on
	/// </value>
	public virtual AbbreviatedObjectId Commit => commit;

	/// <summary>
	/// Get the first line of the commit message of the commit the action will be
	/// performed on.
	/// </summary>
	/// <value>
	/// the first line of the commit message of the commit the action
	///         will be performed on.
	/// </value>
	public virtual string ShortMessage {
		get {
			return shortMessage;
		}
		set {
			this.shortMessage = value;
		}
	}

	public override string ToString() {
		return "Step[" + action + ", " + ((commit == null) ? "null" : commit) + ", " + ((shortMessage == null) ? "null" : shortMessage) + ", " + ((comment == null) ? "" : comment) + "]";
	}
}
