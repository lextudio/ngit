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
using BatchRefUpdate = NGit.BatchRefUpdate;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using RefUpdate = NGit.RefUpdate;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// A command being processed by
/// <see cref="ReceivePack"/>.
/// </summary>
/// <remarks>
/// This command instance roughly translates to the server side representation of
/// the <see cref="RemoteRefUpdate"/> created by the client.
/// </remarks>
public class ReceiveCommand {
	/// <summary>Type of operation requested.</summary>
	public class Type : Sharpen.Enum {
		/// <summary>Create a new ref; the ref must not already exist.</summary>
		[Sharpen.JavaName("CREATE")] public static readonly Type Create = (Type)new Type().Init("CREATE", 0);

		/// <summary>Update an existing ref with a fast-forward update.</summary>
		/// <remarks>
		/// During a fast-forward update no changes will be lost; only new
		/// commits are inserted into the ref.
		/// </remarks>
		[Sharpen.JavaName("UPDATE")] public static readonly Type Update = (Type)new Type().Init("UPDATE", 1);

		/// <summary>Update an existing ref by potentially discarding objects.</summary>
		/// <remarks>
		/// The current value of the ref is not fully reachable from the new
		/// value of the ref, so a successful command may result in one or more
		/// objects becoming unreachable.
		/// </remarks>
		[Sharpen.JavaName("UPDATE_NONFASTFORWARD")] public static readonly Type UpdateNonfastforward = (Type)new Type().Init("UPDATE_NONFASTFORWARD", 2);

		/// <summary>Delete an existing ref; the ref should already exist.</summary>
		[Sharpen.JavaName("DELETE")] public static readonly Type Delete = (Type)new Type().Init("DELETE", 3);

		private static readonly Type[] values_ = { Create, Update, UpdateNonfastforward, Delete };

		public static Type[] Values() {
			return (Type[])values_.Clone();
		}

		public static Type ValueOf(string name) {
			return (Type)Sharpen.Enum.ValueOf(typeof(Type), name);
		}
	}

	/// <summary>Result of the update command.</summary>
	public class Result : Sharpen.Enum {
		/// <summary>The command has not yet been attempted by the server.</summary>
		[Sharpen.JavaName("NOT_ATTEMPTED")] public static readonly Result NotAttempted = (Result)new Result().Init("NOT_ATTEMPTED", 0);

		/// <summary>The server is configured to deny creation of this ref.</summary>
		[Sharpen.JavaName("REJECTED_NOCREATE")] public static readonly Result RejectedNocreate = (Result)new Result().Init("REJECTED_NOCREATE", 1);

		/// <summary>The server is configured to deny deletion of this ref.</summary>
		[Sharpen.JavaName("REJECTED_NODELETE")] public static readonly Result RejectedNodelete = (Result)new Result().Init("REJECTED_NODELETE", 2);

		/// <summary>The update is a non-fast-forward update and isn't permitted.</summary>
		[Sharpen.JavaName("REJECTED_NONFASTFORWARD")] public static readonly Result RejectedNonfastforward = (Result)new Result().Init("REJECTED_NONFASTFORWARD", 3);

		/// <summary>The update affects <c>HEAD</c> and cannot be permitted.</summary>
		[Sharpen.JavaName("REJECTED_CURRENT_BRANCH")] public static readonly Result RejectedCurrentBranch = (Result)new Result().Init("REJECTED_CURRENT_BRANCH", 4);

		/// <summary>One or more objects aren't in the repository.</summary>
		/// <remarks>
		/// This is severe indication of either repository corruption on the
		/// server side, or a bug in the client wherein the client did not supply
		/// all required objects during the pack transfer.
		/// </remarks>
		[Sharpen.JavaName("REJECTED_MISSING_OBJECT")] public static readonly Result RejectedMissingObject = (Result)new Result().Init("REJECTED_MISSING_OBJECT", 5);

		/// <summary>Other failure; see <see cref="ReceiveCommand.Message"/>.</summary>
		[Sharpen.JavaName("REJECTED_OTHER_REASON")] public static readonly Result RejectedOtherReason = (Result)new Result().Init("REJECTED_OTHER_REASON", 6);

		/// <summary>The ref could not be locked and updated atomically; try again.</summary>
		[Sharpen.JavaName("LOCK_FAILURE")] public static readonly Result LockFailure = (Result)new Result().Init("LOCK_FAILURE", 7);

		/// <summary>The change was completed successfully.</summary>
		[Sharpen.JavaName("OK")] public static readonly Result Ok = (Result)new Result().Init("OK", 8);

		private static readonly Result[] values_ = { NotAttempted, RejectedNocreate, RejectedNodelete, RejectedNonfastforward, RejectedCurrentBranch, RejectedMissingObject, RejectedOtherReason, LockFailure, Ok };

		public static Result[] Values() {
			return (Result[])values_.Clone();
		}

		public static Result ValueOf(string name) {
			return (Result)Sharpen.Enum.ValueOf(typeof(Result), name);
		}
	}

	/// <summary>Filter a collection of commands according to result.</summary>
	/// <param name="in">commands to filter.</param>
	/// <param name="want">desired status to filter by.</param>
	/// <returns>
	/// a copy of the command list containing only those commands with
	///         the desired status.
	/// </returns>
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

	/// <summary>Filter a list of commands according to result.</summary>
	/// <param name="commands">commands to filter.</param>
	/// <param name="want">desired status to filter by.</param>
	/// <returns>
	/// a copy of the command list containing only those commands with
	///         the desired status.
	/// </returns>
	public static List<ReceiveCommand> Filter(List<ReceiveCommand> commands, ReceiveCommand.Result want) {
		return Filter((Iterable<ReceiveCommand>)commands, want);
	}

	/// <summary>Set unprocessed commands as failed due to transaction aborted.</summary>
	/// <param name="commands">commands to mark as failed.</param>
	/// <remarks>
	/// If a command is still
	/// <see cref="ReceiveCommand.Result.NotAttempted"/> it
	/// will be set to
	/// <see cref="ReceiveCommand.Result.RejectedOtherReason"/>.
	/// </remarks>
	public static void Abort(Iterable<ReceiveCommand> commands) {
		foreach (ReceiveCommand c in commands) {
			if (c.GetResult() == ReceiveCommand.Result.NotAttempted) {
				c.SetResult(ReceiveCommand.Result.RejectedOtherReason, JGitText.Get().transactionAborted);
			}
		}
	}

	/// <summary>Check whether a command failed due to transaction aborted.</summary>
	/// <param name="cmd">command.</param>
	/// <returns>
	/// whether the command failed due to transaction aborted, as in
	///         <see cref="ReceiveCommand.Abort"/>.
	/// </returns>
	public static bool IsTransactionAborted(ReceiveCommand cmd) {
		return cmd.GetResult() == ReceiveCommand.Result.RejectedOtherReason && cmd.Message.Equals(JGitText.Get().transactionAborted);
	}

	/// <summary>Create a command to switch a reference from object to symbolic.</summary>
	/// <param name="oldId">expected oldId. May be <c>zeroId</c> to create.</param>
	/// <param name="newTarget">new target; must begin with <c>"refs/"</c>.</param>
	/// <param name="name">name of the reference to make symbolic.</param>
	/// <returns>command instance.</returns>
	public static ReceiveCommand Link(ObjectId oldId, string newTarget, string name) {
		return new ReceiveCommand(oldId, newTarget, name);
	}

	/// <summary>Create a command to switch a symbolic reference's target.</summary>
	/// <param name="oldTarget">expected old target. May be null to create.</param>
	/// <param name="newTarget">new target; must begin with <c>"refs/"</c>.</param>
	/// <param name="name">name of the reference to make symbolic.</param>
	/// <returns>command instance.</returns>
	public static ReceiveCommand Link(string oldTarget, string newTarget, string name) {
		return new ReceiveCommand(oldTarget, newTarget, name);
	}

	/// <summary>Create a command to switch a reference from symbolic to object.</summary>
	/// <param name="oldTarget">expected old target.</param>
	/// <param name="newId">new object identifier. May be <c>zeroId()</c> to delete.</param>
	/// <param name="name">name of the reference to convert from symbolic.</param>
	/// <returns>command instance.</returns>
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

	private global::NGit.Ref @ref;

	private ReceiveCommand.Result status = ReceiveCommand.Result.NotAttempted;

	private string message;

	private bool customRefLog;

	private string refLogMessage;

	private bool refLogIncludeResult;

	private bool? forceRefLog;

	/// <summary>
	/// Create a new command for
	/// <see cref="ReceivePack"/>.
	/// </summary>
	/// <param name="oldId">
	/// the expected old object id; must not be null. Use
	///            <see cref="ObjectId.ZeroId"/> to indicate a
	///            ref creation.
	/// </param>
	/// <param name="newId">
	/// the new object id; must not be null. Use
	///            <see cref="ObjectId.ZeroId"/> to indicate a
	///            ref deletion.
	/// </param>
	/// <param name="name">name of the ref being affected.</param>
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
		type = ReceiveCommand.Type.Update;
		if (ObjectId.ZeroId().Equals(oldId)) {
			type = ReceiveCommand.Type.Create;
		}
		if (ObjectId.ZeroId().Equals(newId)) {
			type = ReceiveCommand.Type.Delete;
		}
	}

	/// <summary>
	/// Create a new command for
	/// <see cref="ReceivePack"/>.
	/// </summary>
	/// <param name="oldId">
	/// the old object id; must not be null. Use
	///            <see cref="ObjectId.ZeroId"/> to indicate a
	///            ref creation.
	/// </param>
	/// <param name="newId">
	/// the new object id; must not be null. Use
	///            <see cref="ObjectId.ZeroId"/> to indicate a
	///            ref deletion.
	/// </param>
	/// <param name="name">name of the ref being affected.</param>
	/// <param name="type">
	/// type of the command. Must be
	///            <see cref="ReceiveCommand.Type.Create"/>
	///            if <c>oldId</c> is zero, or
	///            <see cref="ReceiveCommand.Type.Delete"/>
	///            if <c>newId</c> is zero.
	/// </param>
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

	/// <summary>Create a command to switch a reference from object to symbolic.</summary>
	/// <param name="oldId">
	/// the old object id; must not be null. Use
	///            <see cref="ObjectId.ZeroId"/> to indicate a ref creation.
	/// </param>
	/// <param name="newSymref">
	/// new target, must begin with <c>"refs/"</c>. Use <c>null</c>
	///            to indicate a ref deletion.
	/// </param>
	/// <param name="name">name of the reference to make symbolic.</param>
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
			type = ReceiveCommand.Type.Create;
		}
		else if (newSymref != null) {
			type = ReceiveCommand.Type.Update;
		}
		else {
			type = ReceiveCommand.Type.Delete;
		}
		typeIsCorrect = true;
	}

	/// <summary>Create a command to switch a reference from symbolic to object.</summary>
	/// <param name="oldSymref">
	/// expected old target. Use <c>null</c> to indicate a ref
	///            creation.
	/// </param>
	/// <param name="newId">
	/// the new object id; must not be null. Use
	///            <see cref="ObjectId.ZeroId"/> to indicate a ref deletion.
	/// </param>
	/// <param name="name">name of the reference to convert from symbolic.</param>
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
			type = ReceiveCommand.Type.Create;
		}
		else if (!AnyObjectId.IsEqual(ObjectId.ZeroId(), newId)) {
			type = ReceiveCommand.Type.Update;
		}
		else {
			type = ReceiveCommand.Type.Delete;
		}
		typeIsCorrect = true;
	}

	/// <summary>Create a command to switch a symbolic reference's target.</summary>
	/// <param name="oldTarget">
	/// expected old target. Use <c>null</c> to indicate a ref
	///            creation.
	/// </param>
	/// <param name="newTarget">new target. Use <c>null</c> to indicate a ref deletion.</param>
	/// <param name="name">name of the reference to make symbolic.</param>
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
			type = ReceiveCommand.Type.Create;
		}
		else if (newTarget != null) {
			type = ReceiveCommand.Type.Update;
		}
		else {
			type = ReceiveCommand.Type.Delete;
		}
		typeIsCorrect = true;
	}

	/// <summary>Get the old value the client thinks the ref has.</summary>
	/// <value>the old value the client thinks the ref has.</value>
	public virtual ObjectId OldId => oldId;

	/// <summary>Get expected old target for a symbolic reference.</summary>
	/// <value>expected old target for a symbolic reference.</value>
	public virtual string OldSymref => oldSymref;

	/// <summary>Get the requested new value for this ref.</summary>
	/// <value>the requested new value for this ref.</value>
	public virtual ObjectId NewId => newId;

	/// <summary>Get requested new target for a symbolic reference.</summary>
	/// <value>requested new target for a symbolic reference.</value>
	public virtual string NewSymref => newSymref;

	/// <summary>Get the name of the ref being updated.</summary>
	/// <value>the name of the ref being updated.</value>
	public virtual string RefName => name;

	/// <summary>Get the type of this command; see <see cref="ReceiveCommand.Type"/>.</summary>
	/// <returns>the type of this command; see <see cref="ReceiveCommand.Type"/>.</returns>
	public virtual ReceiveCommand.Type GetType() {
		return type;
	}

	/// <summary>Get the ref, if this was advertised by the connection.</summary>
	/// <value>the ref, if this was advertised by the connection.</value>
	public virtual global::NGit.Ref Ref => @ref;

	/// <summary>Get the current status code of this command.</summary>
	/// <returns>the current status code of this command.</returns>
	public virtual ReceiveCommand.Result GetResult() {
		return status;
	}

	/// <summary>Get the message associated with a failure status.</summary>
	/// <value>the message associated with a failure status.</value>
	public virtual string Message => message;

	/// <summary>Set the message to include in the reflog.</summary>
	/// <param name="msg">
	/// the message to describe this change. If null and appendStatus is
	///            false, the reflog will not be updated.
	/// </param>
	/// <param name="appendStatus">
	/// true if the status of the ref change (fast-forward or
	///            forced-update) should be appended to the user supplied message.
	/// </param>
	/// <remarks>
	/// Overrides the default set by <c>setRefLogMessage</c> on any containing
	/// <see cref="BatchRefUpdate"/>.
	/// </remarks>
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

	/// <summary>Don't record this update in the ref's associated reflog.</summary>
	/// <remarks>Equivalent to <c>setRefLogMessage(null, false)</c>.</remarks>
	public virtual void DisableRefLog() {
		customRefLog = true;
		refLogMessage = null;
		refLogIncludeResult = false;
	}

	/// <summary>Force writing a reflog for the updated ref.</summary>
	/// <param name="force">whether to force.</param>
	public virtual void SetForceRefLog(bool force) {
		forceRefLog = Boolean.ValueOf(force);
	}

	/// <summary>
	/// Check whether this command has a custom reflog message setting that should
	/// override defaults in any containing
	/// <see cref="BatchRefUpdate"/>.
	/// </summary>
	/// <returns>whether a custom reflog is set.</returns>
	/// <remarks>
	/// Does not take into account whether <c>#setForceRefLog(boolean)</c> has
	/// been called.
	/// </remarks>
	public virtual bool HasCustomRefLog() {
		return customRefLog;
	}

	/// <summary>Check whether log has been disabled by <see cref="ReceiveCommand.DisableRefLog"/>.</summary>
	/// <value>true if disabled.</value>
	public virtual bool IsRefLogDisabled => refLogMessage == null;

	/// <summary>Get the message to include in the reflog.</summary>
	/// <value>
	/// message the caller wants to include in the reflog; null if the
	///         update should not be logged.
	/// </value>
	public virtual string RefLogMessage => refLogMessage;

	/// <summary>
	/// Check whether the reflog message should include the result of the update,
	/// such as fast-forward or force-update.
	/// </summary>
	/// <value>true if the message should include the result.</value>
	public virtual bool IsRefLogIncludingResult => refLogIncludeResult;

	/// <summary>Check whether the reflog should be written regardless of repo defaults.</summary>
	/// <value>
	/// whether force writing is enabled; <c>null</c> if
	///         <c>#setForceRefLog(boolean)</c> was never called.
	/// </value>
	public virtual bool? IsForceRefLog => forceRefLog;

	/// <summary>Set the status of this command.</summary>
	/// <param name="s">the new status code for this command.</param>
	public virtual void SetResult(ReceiveCommand.Result s) {
		SetResult(s, null);
	}

	/// <summary>Set the status of this command.</summary>
	/// <param name="s">new status code for this command.</param>
	/// <param name="m">optional message explaining the new status.</param>
	public virtual void SetResult(ReceiveCommand.Result s, string m) {
		status = s;
		message = m;
	}

	/// <summary>Update the type of this command by checking for fast-forward.</summary>
	/// <param name="walk">
	/// an instance to perform the merge test with. The caller must
	///            allocate and release this object.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// either oldId or newId is not accessible in the repository
	///             used by the RevWalk. This usually indicates data corruption,
	///             and the command cannot be processed.
	/// </exception>
	/// <remarks>
	/// If the command's current type is UPDATE, a merge test will be performed
	/// using the supplied RevWalk to determine if <see cref="ReceiveCommand.OldId"/> is fully
	/// merged into <see cref="ReceiveCommand.NewId"/>. If some commits are not merged the
	/// update type is changed to
	/// <see cref="ReceiveCommand.Type.UpdateNonfastforward"/>.
	/// </remarks>
	public virtual void UpdateType(RevWalk walk) {
		if (typeIsCorrect) {
			return;
		}
		if (type == ReceiveCommand.Type.Update && !AnyObjectId.IsEqual(oldId, newId)) {
			RevObject o = walk.ParseAny(oldId);
			RevObject n = walk.ParseAny(newId);
			if (!(o is RevCommit) || !(n is RevCommit) || !walk.IsMergedInto((RevCommit)o, (RevCommit)n)) {
				SetType(ReceiveCommand.Type.UpdateNonfastforward);
			}
		}
		typeIsCorrect = true;
	}

	/// <summary>Execute this command during a receive-pack session.</summary>
	/// <param name="rp">receive-pack session.</param>
	/// <remarks>Sets the status of the command as a side effect.</remarks>
	public virtual void Execute(ReceivePack rp) {
		try {
			string expTarget = OldSymref;
			bool detach = NewSymref != null || (type == ReceiveCommand.Type.Delete && expTarget != null);
			RefUpdate ru = rp.Repository.UpdateRef(RefName, detach);
			if (expTarget != null) {
				if (!ru.Ref.IsSymbolic || !ru.Ref.Target.Name.Equals(expTarget)) {
					SetResult(ReceiveCommand.Result.LockFailure);
					return;
				}
			}
			ru.SetRefLogIdent(rp.RefLogIdent);
			ru.SetRefLogMessage(refLogMessage, refLogIncludeResult);
			switch (GetType().Ordinal()) {
			case 3 /* DELETE */:
				if (!ObjectId.ZeroId().Equals(OldId)) {
					// We can only do a CAS style delete if the client
					// didn't bork its delete request by sending the
					// wrong zero id rather than the advertised one.
					//
					ru.SetExpectedOldObjectId(OldId);
				}
				ru.IsForceUpdate = true;
				SetResult(ru.Delete(rp.RevWalk));
				break;
			case 0 /* CREATE */:
			case 1 /* UPDATE */:
			case 2 /* UPDATE_NONFASTFORWARD */:
				ru.IsForceUpdate = rp.AllowNonFastForwards;
				ru.SetExpectedOldObjectId(OldId);
				ru.SetRefLogMessage("push", true);
				//$NON-NLS-1$
				if (NewSymref != null) {
					SetResult(ru.Link(NewSymref));
				}
				else {
					ru.SetNewObjectId(NewId);
					SetResult(ru.Update(rp.RevWalk));
				}
				break;
			}
		}
		catch (System.IO.IOException err) {
			Reject(err);
		}
	}

	internal virtual void SetRef(global::NGit.Ref r) {
		@ref = r;
	}

	internal virtual void SetType(ReceiveCommand.Type t) {
		type = t;
	}

	internal virtual void SetTypeFastForwardUpdate() {
		type = ReceiveCommand.Type.Update;
		typeIsCorrect = true;
	}

	/// <summary>Set the result of this command.</summary>
	/// <param name="r">the new result code for this command.</param>
	public virtual void SetResult(RefUpdate.Result r) {
		switch (r.Ordinal()) {
		case 0 /* NOT_ATTEMPTED */:
			SetResult(ReceiveCommand.Result.NotAttempted);
			break;
		case 1 /* LOCK_FAILURE */:
		case 8 /* IO_FAILURE */:
			SetResult(ReceiveCommand.Result.LockFailure);
			break;
		case 2 /* NO_CHANGE */:
		case 3 /* NEW */:
		case 4 /* FORCED */:
		case 5 /* FAST_FORWARD */:
			SetResult(ReceiveCommand.Result.Ok);
			break;
		case 6 /* REJECTED */:
			SetResult(ReceiveCommand.Result.RejectedNonfastforward);
			break;
		case 7 /* REJECTED_CURRENT_BRANCH */:
			SetResult(ReceiveCommand.Result.RejectedCurrentBranch);
			break;
		case 10 /* REJECTED_MISSING_OBJECT */:
			SetResult(ReceiveCommand.Result.RejectedMissingObject);
			break;
		case 11 /* REJECTED_OTHER_REASON */:
			SetResult(ReceiveCommand.Result.RejectedOtherReason);
			break;
		default:
			SetResult(ReceiveCommand.Result.RejectedOtherReason, r.Name());
			break;
		}
	}

	internal virtual void Reject(System.IO.IOException err) {
		SetResult(ReceiveCommand.Result.RejectedOtherReason, MessageFormat.Format(JGitText.Get().lockError, err.Message));
	}

	public override string ToString() {
		return GetType().Name() + ": " + OldId.Name() + " " + NewId.Name() + " " + RefName;
	}
}
