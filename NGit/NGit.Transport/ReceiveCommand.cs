/*
 * Copyright (C) 2008, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * A command being processed by
 * {@link org.eclipse.jgit.transport.ReceivePack}.
 * <p>
 * This command instance roughly translates to the server side representation of
 * the {@link org.eclipse.jgit.transport.RemoteRefUpdate} created by the client.
 */
public class ReceiveCommand {
	/* Type of operation requested. */
	public class Type : Sharpen.Enum {
		/* Create a new ref; the ref must not already exist. */
		public static readonly Type CREATE = (Type)new Type().Init("CREATE", 0);

		/*
		 * Update an existing ref with a fast-forward update.
		 * <p>
		 * During a fast-forward update no changes will be lost; only new
		 * commits are inserted into the ref.
		 */
		public static readonly Type UPDATE = (Type)new Type().Init("UPDATE", 1);

		/*
		 * Update an existing ref by potentially discarding objects.
		 * <p>
		 * The current value of the ref is not fully reachable from the new
		 * value of the ref, so a successful command may result in one or more
		 * objects becoming unreachable.
		 */
		public static readonly Type UPDATE_NONFASTFORWARD = (Type)new Type().Init("UPDATE_NONFASTFORWARD", 2);

		/* Delete an existing ref; the ref should already exist. */
		public static readonly Type DELETE = (Type)new Type().Init("DELETE", 3);

		private static readonly Type[] values_ = { CREATE, UPDATE, UPDATE_NONFASTFORWARD, DELETE };

		public static Type[] Values() {
			return (Type[])values_.Clone();
		}

		public static Type ValueOf(string name) {
			return (Type)Sharpen.Enum.ValueOf(typeof(Type), name);
		}
	}

	/* Result of the update command. */
	public class Result : Sharpen.Enum {
		/* The command has not yet been attempted by the server. */
		public static readonly Result NOT_ATTEMPTED = (Result)new Result().Init("NOT_ATTEMPTED", 0);

		/* The server is configured to deny creation of this ref. */
		public static readonly Result REJECTED_NOCREATE = (Result)new Result().Init("REJECTED_NOCREATE", 1);

		/* The server is configured to deny deletion of this ref. */
		public static readonly Result REJECTED_NODELETE = (Result)new Result().Init("REJECTED_NODELETE", 2);

		/* The update is a non-fast-forward update and isn't permitted. */
		public static readonly Result REJECTED_NONFASTFORWARD = (Result)new Result().Init("REJECTED_NONFASTFORWARD", 3);

		/* The update affects <code>HEAD</code> and cannot be permitted. */
		public static readonly Result REJECTED_CURRENT_BRANCH = (Result)new Result().Init("REJECTED_CURRENT_BRANCH", 4);

		/*
		 * One or more objects aren't in the repository.
		 * <p>
		 * This is severe indication of either repository corruption on the
		 * server side, or a bug in the client wherein the client did not supply
		 * all required objects during the pack transfer.
		 */
		public static readonly Result REJECTED_MISSING_OBJECT = (Result)new Result().Init("REJECTED_MISSING_OBJECT", 5);

		/* Other failure; see {@link ReceiveCommand#getMessage()}. */
		public static readonly Result REJECTED_OTHER_REASON = (Result)new Result().Init("REJECTED_OTHER_REASON", 6);

		/* The ref could not be locked and updated atomically; try again. */
		public static readonly Result LOCK_FAILURE = (Result)new Result().Init("LOCK_FAILURE", 7);

		/* The change was completed successfully. */
		public static readonly Result OK = (Result)new Result().Init("OK", 8);

		private static readonly Result[] values_ = { NOT_ATTEMPTED, REJECTED_NOCREATE, REJECTED_NODELETE, REJECTED_NONFASTFORWARD, REJECTED_CURRENT_BRANCH, REJECTED_MISSING_OBJECT, REJECTED_OTHER_REASON, LOCK_FAILURE, OK };

		public static Result[] Values() {
			return (Result[])values_.Clone();
		}

		public static Result ValueOf(string name) {
			return (Result)Sharpen.Enum.ValueOf(typeof(Result), name);
		}
	}

	/*
	 * Filter a collection of commands according to result.
	 *
	 * @param in
	 *            commands to filter.
	 * @param want
	 *            desired status to filter by.
	 * @return a copy of the command list containing only those commands with
	 *         the desired status.
	 * @since 4.2
	 */
	public static List<ReceiveCommand> Filter(Iterable<ReceiveCommand> @in, ReceiveCommand.Result want) {
		List<ReceiveCommand> r;
		if (@in is Collection<ReceiveCommand> all) {
			r = new ArrayList<ReceiveCommand>(all.Size());
		}
		else {
			r = new ArrayList<ReceiveCommand>();
		}
		foreach (ReceiveCommand cmd in @in) {
			if (cmd.GetResult() == want) {
				r.Add(cmd);
			}
		}
		return r;
	}

	/*
	 * Filter a list of commands according to result.
	 *
	 * @param commands
	 *            commands to filter.
	 * @param want
	 *            desired status to filter by.
	 * @return a copy of the command list containing only those commands with
	 *         the desired status.
	 * @since 2.0
	 */
	public static List<ReceiveCommand> Filter(List<ReceiveCommand> commands, ReceiveCommand.Result want) {
		return Filter((Iterable<ReceiveCommand>)commands, want);
	}

	/*
	 * Set unprocessed commands as failed due to transaction aborted.
	 * <p>
	 * If a command is still
	 * {@link org.eclipse.jgit.transport.ReceiveCommand.Result#NOT_ATTEMPTED} it
	 * will be set to
	 * {@link org.eclipse.jgit.transport.ReceiveCommand.Result#REJECTED_OTHER_REASON}.
	 *
	 * @param commands
	 *            commands to mark as failed.
	 * @since 4.2
	 */
	public static void Abort(Iterable<ReceiveCommand> commands) {
		foreach (ReceiveCommand c in commands) {
			if (c.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
				c.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().transactionAborted);
			}
		}
	}

	/*
	 * Check whether a command failed due to transaction aborted.
	 *
	 * @param cmd
	 *            command.
	 * @return whether the command failed due to transaction aborted, as in
	 *         {@link #abort(Iterable)}.
	 * @since 4.9
	 */
	public static bool IsTransactionAborted(ReceiveCommand cmd) {
		return cmd.GetResult() == ReceiveCommand.Result.REJECTED_OTHER_REASON && cmd.GetMessage().Equals(JGitText.Get().transactionAborted);
	}

	/*
	 * Create a command to switch a reference from object to symbolic.
	 *
	 * @param oldId
	 *            expected oldId. May be {@code zeroId} to create.
	 * @param newTarget
	 *            new target; must begin with {@code "refs/"}.
	 * @param name
	 *            name of the reference to make symbolic.
	 * @return command instance.
	 * @since 4.10
	 */
	public static ReceiveCommand Link(ObjectId oldId, string newTarget, string name) {
		return new ReceiveCommand(oldId, newTarget, name);
	}

	/*
	 * Create a command to switch a symbolic reference's target.
	 *
	 * @param oldTarget
	 *            expected old target. May be null to create.
	 * @param newTarget
	 *            new target; must begin with {@code "refs/"}.
	 * @param name
	 *            name of the reference to make symbolic.
	 * @return command instance.
	 * @since 4.10
	 */
	public static ReceiveCommand Link(string oldTarget, string newTarget, string name) {
		return new ReceiveCommand(oldTarget, newTarget, name);
	}

	/*
	 * Create a command to switch a reference from symbolic to object.
	 *
	 * @param oldTarget
	 *            expected old target.
	 * @param newId
	 *            new object identifier. May be {@code zeroId()} to delete.
	 * @param name
	 *            name of the reference to convert from symbolic.
	 * @return command instance.
	 * @since 4.10
	 */
	public static ReceiveCommand Unlink(string oldTarget, ObjectId newId, string name) {
		return new ReceiveCommand(oldTarget, newId, name);
	}

	private readonly ObjectId oldId;

	private readonly string oldSymref;

	private readonly ObjectId newId;

	private readonly string newSymref;

	private readonly string name;

	private ReceiveCommand.Type type;

	private bool typeIsCorrect;

	private Ref @ref;

	private ReceiveCommand.Result status = ReceiveCommand.Result.NOT_ATTEMPTED;

	private string message;

	private bool customRefLog;

	private string refLogMessage;

	private bool refLogIncludeResult;

	private bool? forceRefLog;

	/*
	 * Create a new command for
	 * {@link org.eclipse.jgit.transport.ReceivePack}.
	 *
	 * @param oldId
	 *            the expected old object id; must not be null. Use
	 *            {@link org.eclipse.jgit.lib.ObjectId#zeroId()} to indicate a
	 *            ref creation.
	 * @param newId
	 *            the new object id; must not be null. Use
	 *            {@link org.eclipse.jgit.lib.ObjectId#zeroId()} to indicate a
	 *            ref deletion.
	 * @param name
	 *            name of the ref being affected.
	 */
	public ReceiveCommand(ObjectId oldId, ObjectId newId, string name) {
		if (oldId == null) {
			throw new System.ArgumentException(JGitText.Get().oldIdMustNotBeNull);
		}
		if (newId == null) {
			throw new System.ArgumentException(JGitText.Get().newIdMustNotBeNull);
		}
		if (name == null || name.IsEmpty()) {
			throw new System.ArgumentException(JGitText.Get().nameMustNotBeNullOrEmpty);
		}
		this.oldId = oldId;
		this.oldSymref = null;
		this.newId = newId;
		this.newSymref = null;
		this.name = name;
		type = ReceiveCommand.Type.UPDATE;
		if (ObjectId.ZeroId().Equals(oldId)) {
			type = ReceiveCommand.Type.CREATE;
		}
		if (ObjectId.ZeroId().Equals(newId)) {
			type = ReceiveCommand.Type.DELETE;
		}
	}

	/*
	 * Create a new command for
	 * {@link org.eclipse.jgit.transport.ReceivePack}.
	 *
	 * @param oldId
	 *            the old object id; must not be null. Use
	 *            {@link org.eclipse.jgit.lib.ObjectId#zeroId()} to indicate a
	 *            ref creation.
	 * @param newId
	 *            the new object id; must not be null. Use
	 *            {@link org.eclipse.jgit.lib.ObjectId#zeroId()} to indicate a
	 *            ref deletion.
	 * @param name
	 *            name of the ref being affected.
	 * @param type
	 *            type of the command. Must be
	 *            {@link org.eclipse.jgit.transport.ReceiveCommand.Type#CREATE}
	 *            if {@code
	 *            oldId} is zero, or
	 *            {@link org.eclipse.jgit.transport.ReceiveCommand.Type#DELETE}
	 *            if {@code newId} is zero.
	 * @since 2.0
	 */
	public ReceiveCommand(ObjectId oldId, ObjectId newId, string name, ReceiveCommand.Type type) {
		if (oldId == null) {
			throw new System.ArgumentException(JGitText.Get().oldIdMustNotBeNull);
		}
		if (newId == null) {
			throw new System.ArgumentException(JGitText.Get().newIdMustNotBeNull);
		}
		if (name == null || name.IsEmpty()) {
			throw new System.ArgumentException(JGitText.Get().nameMustNotBeNullOrEmpty);
		}
		this.oldId = oldId;
		this.oldSymref = null;
		this.newId = newId;
		this.newSymref = null;
		this.name = name;
		switch (type.Ordinal()) {
		case 0 /* CREATE */:
			if (!ObjectId.ZeroId().Equals(oldId)) {
				throw new System.ArgumentException(JGitText.Get().createRequiresZeroOldId);
			}
			break;
		case 3 /* DELETE */:
			if (!ObjectId.ZeroId().Equals(newId)) {
				throw new System.ArgumentException(JGitText.Get().deleteRequiresZeroNewId);
			}
			break;
		case 1 /* UPDATE */:
		case 2 /* UPDATE_NONFASTFORWARD */:
			if (ObjectId.ZeroId().Equals(newId) || ObjectId.ZeroId().Equals(oldId)) {
				throw new System.ArgumentException(JGitText.Get().updateRequiresOldIdAndNewId);
			}
			break;
		default:
			throw new System.InvalidOperationException(JGitText.Get().enumValueNotSupported0);
		}
		this.type = type;
	}

	/*
	 * Create a command to switch a reference from object to symbolic.
	 *
	 * @param oldId
	 *            the old object id; must not be null. Use
	 *            {@link ObjectId#zeroId()} to indicate a ref creation.
	 * @param newSymref
	 *            new target, must begin with {@code "refs/"}. Use {@code null}
	 *            to indicate a ref deletion.
	 * @param name
	 *            name of the reference to make symbolic.
	 * @since 4.10
	 */
	private ReceiveCommand(ObjectId oldId, string newSymref, string name) {
		if (oldId == null) {
			throw new System.ArgumentException(JGitText.Get().oldIdMustNotBeNull);
		}
		if (name == null || name.IsEmpty()) {
			throw new System.ArgumentException(JGitText.Get().nameMustNotBeNullOrEmpty);
		}
		this.oldId = oldId;
		this.oldSymref = null;
		this.newId = ObjectId.ZeroId();
		this.newSymref = newSymref;
		this.name = name;
		if (AnyObjectId.IsEqual(ObjectId.ZeroId(), oldId)) {
			type = ReceiveCommand.Type.CREATE;
		}
		else if (newSymref != null) {
			type = ReceiveCommand.Type.UPDATE;
		}
		else {
			type = ReceiveCommand.Type.DELETE;
		}
		typeIsCorrect = true;
	}

	/*
	 * Create a command to switch a reference from symbolic to object.
	 *
	 * @param oldSymref
	 *            expected old target. Use {@code null} to indicate a ref
	 *            creation.
	 * @param newId
	 *            the new object id; must not be null. Use
	 *            {@link ObjectId#zeroId()} to indicate a ref deletion.
	 * @param name
	 *            name of the reference to convert from symbolic.
	 * @since 4.10
	 */
	private ReceiveCommand(string oldSymref, ObjectId newId, string name) {
		if (newId == null) {
			throw new System.ArgumentException(JGitText.Get().newIdMustNotBeNull);
		}
		if (name == null || name.IsEmpty()) {
			throw new System.ArgumentException(JGitText.Get().nameMustNotBeNullOrEmpty);
		}
		this.oldId = ObjectId.ZeroId();
		this.oldSymref = oldSymref;
		this.newId = newId;
		this.newSymref = null;
		this.name = name;
		if (oldSymref == null) {
			type = ReceiveCommand.Type.CREATE;
		}
		else if (!AnyObjectId.IsEqual(ObjectId.ZeroId(), newId)) {
			type = ReceiveCommand.Type.UPDATE;
		}
		else {
			type = ReceiveCommand.Type.DELETE;
		}
		typeIsCorrect = true;
	}

	/*
	 * Create a command to switch a symbolic reference's target.
	 *
	 * @param oldTarget
	 *            expected old target. Use {@code null} to indicate a ref
	 *            creation.
	 * @param newTarget
	 *            new target. Use {@code null} to indicate a ref deletion.
	 * @param name
	 *            name of the reference to make symbolic.
	 * @since 4.10
	 */
	private ReceiveCommand(string oldTarget, string newTarget, string name) {
		if (name == null || name.IsEmpty()) {
			throw new System.ArgumentException(JGitText.Get().nameMustNotBeNullOrEmpty);
		}
		this.oldId = ObjectId.ZeroId();
		this.oldSymref = oldTarget;
		this.newId = ObjectId.ZeroId();
		this.newSymref = newTarget;
		this.name = name;
		if (oldTarget == null) {
			if (newTarget == null) {
				throw new System.ArgumentException(JGitText.Get().bothRefTargetsMustNotBeNull);
			}
			type = ReceiveCommand.Type.CREATE;
		}
		else if (newTarget != null) {
			type = ReceiveCommand.Type.UPDATE;
		}
		else {
			type = ReceiveCommand.Type.DELETE;
		}
		typeIsCorrect = true;
	}

	/*
	 * Get the old value the client thinks the ref has.
	 *
	 * @return the old value the client thinks the ref has.
	 */
	public virtual ObjectId GetOldId() {
		return oldId;
	}

	/*
	 * Get expected old target for a symbolic reference.
	 *
	 * @return expected old target for a symbolic reference.
	 * @since 4.10
	 */
	public virtual string GetOldSymref() {
		return oldSymref;
	}

	/*
	 * Get the requested new value for this ref.
	 *
	 * @return the requested new value for this ref.
	 */
	public virtual ObjectId GetNewId() {
		return newId;
	}

	/*
	 * Get requested new target for a symbolic reference.
	 *
	 * @return requested new target for a symbolic reference.
	 * @since 4.10
	 */
	public virtual string GetNewSymref() {
		return newSymref;
	}

	/*
	 * Get the name of the ref being updated.
	 *
	 * @return the name of the ref being updated.
	 */
	public virtual string GetRefName() {
		return name;
	}

	/*
	 * Get the type of this command; see {@link Type}.
	 *
	 * @return the type of this command; see {@link Type}.
	 */
	public virtual ReceiveCommand.Type GetType() {
		return type;
	}

	/*
	 * Get the ref, if this was advertised by the connection.
	 *
	 * @return the ref, if this was advertised by the connection.
	 */
	public virtual Ref GetRef() {
		return @ref;
	}

	/*
	 * Get the current status code of this command.
	 *
	 * @return the current status code of this command.
	 */
	public virtual ReceiveCommand.Result GetResult() {
		return status;
	}

	/*
	 * Get the message associated with a failure status.
	 *
	 * @return the message associated with a failure status.
	 */
	public virtual string GetMessage() {
		return message;
	}

	/*
	 * Set the message to include in the reflog.
	 * <p>
	 * Overrides the default set by {@code setRefLogMessage} on any containing
	 * {@link org.eclipse.jgit.lib.BatchRefUpdate}.
	 *
	 * @param msg
	 *            the message to describe this change. If null and appendStatus is
	 *            false, the reflog will not be updated.
	 * @param appendStatus
	 *            true if the status of the ref change (fast-forward or
	 *            forced-update) should be appended to the user supplied message.
	 * @since 4.9
	 */
	public virtual void SetRefLogMessage(string msg, bool appendStatus) {
		customRefLog = true;
		if (msg == null && !appendStatus) {
			DisableRefLog();
		}
		else if (msg == null && appendStatus) {
			refLogMessage = "";
			//$NON-NLS-1$
			refLogIncludeResult = true;
		}
		else {
			refLogMessage = msg;
			refLogIncludeResult = appendStatus;
		}
	}

	/*
	 * Don't record this update in the ref's associated reflog.
	 * <p>
	 * Equivalent to {@code setRefLogMessage(null, false)}.
	 *
	 * @since 4.9
	 */
	public virtual void DisableRefLog() {
		customRefLog = true;
		refLogMessage = null;
		refLogIncludeResult = false;
	}

	/*
	 * Force writing a reflog for the updated ref.
	 *
	 * @param force whether to force.
	 * @since 4.9
	 */
	public virtual void SetForceRefLog(bool force) {
		forceRefLog = Boolean.ValueOf(force);
	}

	/*
	 * Check whether this command has a custom reflog message setting that should
	 * override defaults in any containing
	 * {@link org.eclipse.jgit.lib.BatchRefUpdate}.
	 * <p>
	 * Does not take into account whether {@code #setForceRefLog(boolean)} has
	 * been called.
	 *
	 * @return whether a custom reflog is set.
	 * @since 4.9
	 */
	public virtual bool HasCustomRefLog() {
		return customRefLog;
	}

	/*
	 * Check whether log has been disabled by {@link #disableRefLog()}.
	 *
	 * @return true if disabled.
	 * @since 4.9
	 */
	public virtual bool IsRefLogDisabled() {
		return refLogMessage == null;
	}

	/*
	 * Get the message to include in the reflog.
	 *
	 * @return message the caller wants to include in the reflog; null if the
	 *         update should not be logged.
	 * @since 4.9
	 */
	public virtual string GetRefLogMessage() {
		return refLogMessage;
	}

	/*
	 * Check whether the reflog message should include the result of the update,
	 * such as fast-forward or force-update.
	 *
	 * @return true if the message should include the result.
	 * @since 4.9
	 */
	public virtual bool IsRefLogIncludingResult() {
		return refLogIncludeResult;
	}

	/*
	 * Check whether the reflog should be written regardless of repo defaults.
	 *
	 * @return whether force writing is enabled; {@code null} if
	 *         {@code #setForceRefLog(boolean)} was never called.
	 * @since 4.9
	 */
	public virtual bool? IsForceRefLog() {
		return forceRefLog;
	}

	/*
	 * Set the status of this command.
	 *
	 * @param s
	 *            the new status code for this command.
	 */
	public virtual void SetResult(ReceiveCommand.Result s) {
		SetResult(s, null);
	}

	/*
	 * Set the status of this command.
	 *
	 * @param s
	 *            new status code for this command.
	 * @param m
	 *            optional message explaining the new status.
	 */
	public virtual void SetResult(ReceiveCommand.Result s, string m) {
		status = s;
		message = m;
	}

	/*
	 * Update the type of this command by checking for fast-forward.
	 * <p>
	 * If the command's current type is UPDATE, a merge test will be performed
	 * using the supplied RevWalk to determine if {@link #getOldId()} is fully
	 * merged into {@link #getNewId()}. If some commits are not merged the
	 * update type is changed to
	 * {@link org.eclipse.jgit.transport.ReceiveCommand.Type#UPDATE_NONFASTFORWARD}.
	 *
	 * @param walk
	 *            an instance to perform the merge test with. The caller must
	 *            allocate and release this object.
	 * @throws java.io.IOException
	 *             either oldId or newId is not accessible in the repository
	 *             used by the RevWalk. This usually indicates data corruption,
	 *             and the command cannot be processed.
	 */
	public virtual void UpdateType(RevWalk walk) {
		if (typeIsCorrect) {
			return;
		}
		if (type == ReceiveCommand.Type.UPDATE && !AnyObjectId.IsEqual(oldId, newId)) {
			RevObject o = walk.ParseAny(oldId);
			RevObject n = walk.ParseAny(newId);
			if (!(o is RevCommit) || !(n is RevCommit) || !walk.IsMergedInto((RevCommit)o, (RevCommit)n)) {
				SetType(ReceiveCommand.Type.UPDATE_NONFASTFORWARD);
			}
		}
		typeIsCorrect = true;
	}

	/*
	 * Execute this command during a receive-pack session.
	 * <p>
	 * Sets the status of the command as a side effect.
	 *
	 * @param rp
	 *            receive-pack session.
	 * @since 5.6
	 */
	public virtual void Execute(ReceivePack rp) {
		try {
			string expTarget = GetOldSymref();
			bool detach = GetNewSymref() != null || (type == ReceiveCommand.Type.DELETE && expTarget != null);
			RefUpdate ru = rp.GetRepository().UpdateRef(GetRefName(), detach);
			if (expTarget != null) {
				if (!ru.GetRef().IsSymbolic() || !ru.GetRef().GetTarget().GetName().Equals(expTarget)) {
					SetResult(ReceiveCommand.Result.LOCK_FAILURE);
					return;
				}
			}
			ru.SetRefLogIdent(rp.GetRefLogIdent());
			ru.SetRefLogMessage(refLogMessage, refLogIncludeResult);
			switch (GetType().Ordinal()) {
			case 3 /* DELETE */:
				if (!ObjectId.ZeroId().Equals(GetOldId())) {
					// We can only do a CAS style delete if the client
					// didn't bork its delete request by sending the
					// wrong zero id rather than the advertised one.
					//
					ru.SetExpectedOldObjectId(GetOldId());
				}
				ru.SetForceUpdate(true);
				SetResult(ru.Delete(rp.GetRevWalk()));
				break;
			case 0 /* CREATE */:
			case 1 /* UPDATE */:
			case 2 /* UPDATE_NONFASTFORWARD */:
				ru.SetForceUpdate(rp.IsAllowNonFastForwards());
				ru.SetExpectedOldObjectId(GetOldId());
				ru.SetRefLogMessage("push", true);
				//$NON-NLS-1$
				if (GetNewSymref() != null) {
					SetResult(ru.Link(GetNewSymref()));
				}
				else {
					ru.SetNewObjectId(GetNewId());
					SetResult(ru.Update(rp.GetRevWalk()));
				}
				break;
			}
		}
		catch (System.IO.IOException err) {
			Reject(err);
		}
	}

	internal virtual void SetRef(Ref r) {
		@ref = r;
	}

	internal virtual void SetType(ReceiveCommand.Type t) {
		type = t;
	}

	internal virtual void SetTypeFastForwardUpdate() {
		type = ReceiveCommand.Type.UPDATE;
		typeIsCorrect = true;
	}

	/*
	 * Set the result of this command.
	 *
	 * @param r
	 *            the new result code for this command.
	 */
	public virtual void SetResult(RefUpdate.Result r) {
		switch (r.Ordinal()) {
		case 0 /* NOT_ATTEMPTED */:
			SetResult(ReceiveCommand.Result.NOT_ATTEMPTED);
			break;
		case 1 /* LOCK_FAILURE */:
		case 8 /* IO_FAILURE */:
			SetResult(ReceiveCommand.Result.LOCK_FAILURE);
			break;
		case 2 /* NO_CHANGE */:
		case 3 /* NEW */:
		case 4 /* FORCED */:
		case 5 /* FAST_FORWARD */:
			SetResult(ReceiveCommand.Result.OK);
			break;
		case 6 /* REJECTED */:
			SetResult(ReceiveCommand.Result.REJECTED_NONFASTFORWARD);
			break;
		case 7 /* REJECTED_CURRENT_BRANCH */:
			SetResult(ReceiveCommand.Result.REJECTED_CURRENT_BRANCH);
			break;
		case 10 /* REJECTED_MISSING_OBJECT */:
			SetResult(ReceiveCommand.Result.REJECTED_MISSING_OBJECT);
			break;
		case 11 /* REJECTED_OTHER_REASON */:
			SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON);
			break;
		default:
			SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, r.Name());
			break;
		}
	}

	internal virtual void Reject(System.IO.IOException err) {
		SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, MessageFormat.Format(JGitText.Get().lockError, err.Message));
	}

	public override string ToString() {
		return GetType().Name() + ": " + GetOldId().Name() + " " + GetNewId().Name() + " " + GetRefName();
	}
}
