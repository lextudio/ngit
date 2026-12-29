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

/*
 * Describes a single line in a file formatted like the git-rebase-todo file.
 *
 * @since 3.2
 */
public class RebaseTodoLine {
	/*
	 * Describes rebase actions
	 */
	public class Action : Sharpen.Enum {
		/* Use commit */
		public static readonly Action PICK = (Action)new Action("pick", "p").Init("PICK", 0);

		/* Use commit, but edit the commit message */
		public static readonly Action REWORD = (Action)new Action("reword", "r").Init("REWORD", 1);

		/* Use commit, but stop for amending */
		public static readonly Action EDIT = (Action)new Action("edit", "e").Init("EDIT", 2);

		/* Use commit, but meld into previous commit */
		public static readonly Action SQUASH = (Action)new Action("squash", "s").Init("SQUASH", 3);

		/* like "squash", but discard this commit's log message */
		public static readonly Action FIXUP = (Action)new Action("fixup", "f").Init("FIXUP", 4);

		/*
		 * A comment in the file. Also blank lines (or lines containing only
		 * whitespaces) are reported as comments
		 */
		public static readonly Action COMMENT = (Action)new Action("comment", "#").Init("COMMENT", 5);

		private static readonly Action[] values_ = { PICK, REWORD, EDIT, SQUASH, FIXUP, COMMENT };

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

		/*
		 * Get full action token name
		 *
		 * @return full action token name
		 */
		public virtual string ToToken() {
			return this.token;
		}

		public override string ToString() {
			return "Action[" + token + "]";
		}

		/*
		 * Parse a token
		 *
		 * @param token
		 *            token to parse
		 * @return the Action
		 */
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

	/*
	 * Create a new comment line
	 *
	 * @param newComment
	 *            the new comment
	 */
	public RebaseTodoLine(string newComment) {
		this.action = RebaseTodoLine.Action.COMMENT;
		SetComment(newComment);
		this.commit = null;
		this.shortMessage = null;
	}

	/*
	 * Create a new non-comment line
	 *
	 * @param action
	 *            a {@link org.eclipse.jgit.lib.RebaseTodoLine.Action} object.
	 * @param commit
	 *            a {@link org.eclipse.jgit.lib.AbbreviatedObjectId} object.
	 * @param shortMessage
	 *            a {@link java.lang.String} object.
	 */
	public RebaseTodoLine(RebaseTodoLine.Action action, AbbreviatedObjectId commit, string shortMessage) {
		this.action = action;
		this.commit = commit;
		this.shortMessage = shortMessage;
		this.comment = null;
	}

	/*
	 * Get rebase action type
	 *
	 * @return rebase action type
	 */
	public virtual RebaseTodoLine.Action GetAction() {
		return action;
	}

	/*
	 * Set the action. It's not allowed to set a non-comment action on a line
	 * which was a comment line before. But you are allowed to set the comment
	 * action on a non-comment line and afterwards change the action back to
	 * non-comment.
	 *
	 * @param newAction
	 *            a {@link org.eclipse.jgit.lib.RebaseTodoLine.Action} object.
	 * @throws org.eclipse.jgit.errors.IllegalTodoFileModification
	 *             on attempt to set a non-comment action on a line which was a
	 *             comment line before.
	 */
	public virtual void SetAction(RebaseTodoLine.Action newAction) {
		if (!RebaseTodoLine.Action.COMMENT.Equals(action) && RebaseTodoLine.Action.COMMENT.Equals(newAction)) {
			// transforming from non-comment to comment
			if (comment == null) {
				comment = "# " + action.token + " " + ((commit == null) ? "null" : commit.Name()) + " " + ((shortMessage == null) ? "null" : shortMessage);
			}
			//$NON-NLS-1$
		}
		else if (RebaseTodoLine.Action.COMMENT.Equals(action) && !RebaseTodoLine.Action.COMMENT.Equals(newAction)) {
			// transforming from comment to non-comment
			if (commit == null) {
				throw new IllegalTodoFileModification(MessageFormat.Format(JGitText.Get().cannotChangeActionOnComment, action, newAction));
			}
		}
		this.action = newAction;
	}

	/*
	 * <p>
	 * Set a comment for this line that is used if this line's
	 * {@link org.eclipse.jgit.lib.RebaseTodoLine#action} is a {@link org.eclipse.jgit.lib.RebaseTodoLine.Action#COMMENT}
	 * </p>
	 * It's allowed to unset the comment by calling
	 * <code>setComment(null)</code> <br>
	 * A valid comment either starts with a hash (i.e. <code>'#'</code>), is an
	 * empty string, or consists of only spaces and tabs.<br>
	 * If the argument <code>newComment</code> doesn't match these requirements
	 * an Exception is thrown.
	 *
	 * @param newComment
	 *            the comment
	 */
	public virtual void SetComment(string newComment) {
		if (newComment == null) {
			this.comment = null;
			return;
		}
		if (newComment.Contains("\n") || newComment.Contains("\r")) {
			throw CreateInvalidCommentException(newComment);
		}
		if (newComment.TrimAscii().Length == 0 || newComment.StartsWithOrdinal("#")) {
			//$NON-NLS-1$
			this.comment = newComment;
			return;
		}
		throw CreateInvalidCommentException(newComment);
	}

	private static System.ArgumentException CreateInvalidCommentException(string newComment) {
		return new System.ArgumentException(MessageFormat.Format(JGitText.Get().argumentIsNotAValidCommentString, newComment));
	}

	/*
	 * Get abbreviated commit SHA-1 of commit that action will be performed on
	 *
	 * @return abbreviated commit SHA-1 of commit that action will be performed
	 *         on
	 */
	public virtual AbbreviatedObjectId GetCommit() {
		return commit;
	}

	/*
	 * Get the first line of the commit message of the commit the action will be
	 * performed on.
	 *
	 * @return the first line of the commit message of the commit the action
	 *         will be performed on.
	 */
	public virtual string GetShortMessage() {
		return shortMessage;
	}

	/*
	 * Set short message
	 *
	 * @param shortMessage
	 *            a short message.
	 */
	public virtual void SetShortMessage(string shortMessage) {
		this.shortMessage = shortMessage;
	}

	/*
	 * Get a comment
	 *
	 * @return a comment. If the line is a comment line then the comment is
	 *         returned. Lines starting with # or blank lines or lines
	 *         containing only spaces and tabs are considered as comment lines.
	 *         The complete line is returned (e.g. including the '#')
	 */
	public virtual string GetComment() {
		return comment;
	}

	public override string ToString() {
		return "Step[" + action + ", " + ((commit == null) ? "null" : commit) + ", " + ((shortMessage == null) ? "null" : shortMessage) + ", " + ((comment == null) ? "" : comment) + "]";
	}
}
