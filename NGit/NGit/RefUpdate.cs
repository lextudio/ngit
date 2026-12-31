/*
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using References = NGit.Util.References;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Creates, updates or deletes any reference.</summary>
public abstract class RefUpdate {
	/// <summary>Status of an update request.</summary>
	/// <remarks>
	/// New values may be added to this enum in the future. Callers may assume that
	/// unknown values are failures, and may generally treat them the same as
	/// <see cref="RefUpdate.Result.RejectedOtherReason"/>.
	/// </remarks>
	public class Result : Sharpen.Enum {
		/// <summary>The ref update/delete has not been attempted by the caller.</summary>
		[Sharpen.JavaName("NOT_ATTEMPTED")] public static readonly Result NotAttempted = (Result)new Result().Init("NOT_ATTEMPTED", 0);

		/// <summary>The ref could not be locked for update/delete.</summary>
		/// <remarks>
		/// This is generally a transient failure and is usually caused by
		/// another process trying to access the ref at the same time as this
		/// process was trying to update it. It is possible a future operation
		/// will be successful.
		/// </remarks>
		[Sharpen.JavaName("LOCK_FAILURE")] public static readonly Result LockFailure = (Result)new Result().Init("LOCK_FAILURE", 1);

		/// <summary>Same value already stored.</summary>
		/// <remarks>
		/// Both the old value and the new value are identical. No change was
		/// necessary for an update. For delete the branch is removed.
		/// </remarks>
		[Sharpen.JavaName("NO_CHANGE")] public static readonly Result NoChange = (Result)new Result().Init("NO_CHANGE", 2);

		/// <summary>The ref was created locally for an update, but ignored for delete.</summary>
		/// <remarks>
		/// The ref did not exist when the update started, but it was created
		/// successfully with the new value.
		/// </remarks>
		[Sharpen.JavaName("NEW")] public static readonly Result New = (Result)new Result().Init("NEW", 3);

		/// <summary>The ref had to be forcefully updated/deleted.</summary>
		/// <remarks>
		/// The ref already existed but its old value was not fully merged into
		/// the new value. The configuration permitted a forced update to take
		/// place, so ref now contains the new value. History associated with the
		/// objects not merged may no longer be reachable.
		/// </remarks>
		[Sharpen.JavaName("FORCED")] public static readonly Result Forced = (Result)new Result().Init("FORCED", 4);

		/// <summary>The ref was updated/deleted in a fast-forward way.</summary>
		/// <remarks>
		/// The tracking ref already existed and its old value was fully merged
		/// into the new value. No history was made unreachable.
		/// </remarks>
		[Sharpen.JavaName("FAST_FORWARD")] public static readonly Result FastForward = (Result)new Result().Init("FAST_FORWARD", 5);

		/// <summary>Not a fast-forward and not stored.</summary>
		/// <remarks>
		/// <para>
		/// The tracking ref already existed but its old value was not fully
		/// merged into the new value. The configuration did not allow a forced
		/// update/delete to take place, so ref still contains the old value. No
		/// previous history was lost.
		/// </para><para>
		/// Note: Despite the general name, this result only refers to the
		/// non-fast-forward case. For more general errors, see <see cref="RefUpdate.Result.RejectedOtherReason"/>.</para>
		/// </remarks>
		[Sharpen.JavaName("REJECTED")] public static readonly Result Rejected = (Result)new Result().Init("REJECTED", 6);

		/// <summary>Rejected because trying to delete the current branch.</summary>
		/// <remarks>Has no meaning for update.</remarks>
		[Sharpen.JavaName("REJECTED_CURRENT_BRANCH")] public static readonly Result RejectedCurrentBranch = (Result)new Result().Init("REJECTED_CURRENT_BRANCH", 7);

		/// <summary>The ref was probably not updated/deleted because of I/O error.</summary>
		/// <remarks>
		/// <para>
		/// Unexpected I/O error occurred when writing new ref. Such error may
		/// result in uncertain state, but most probably ref was not updated.
		/// </para><para>
		/// This kind of error doesn't include <see cref="RefUpdate.Result.LockFailure"/>, which is a
		/// different case.</para>
		/// </remarks>
		[Sharpen.JavaName("IO_FAILURE")] public static readonly Result IoFailure = (Result)new Result().Init("IO_FAILURE", 8);

		/// <summary>The ref was renamed from another name</summary>
		[Sharpen.JavaName("RENAMED")] public static readonly Result Renamed = (Result)new Result().Init("RENAMED", 9);

		/// <summary>One or more objects aren't in the repository.</summary>
		/// <remarks>
		/// This is severe indication of either repository corruption on the
		/// server side, or a bug in the client wherein the client did not supply
		/// all required objects during the pack transfer.
		/// </remarks>
		[Sharpen.JavaName("REJECTED_MISSING_OBJECT")] public static readonly Result RejectedMissingObject = (Result)new Result().Init("REJECTED_MISSING_OBJECT", 10);

		/// <summary>Rejected for some other reason not covered by another enum value.</summary>
		[Sharpen.JavaName("REJECTED_OTHER_REASON")] public static readonly Result RejectedOtherReason = (Result)new Result().Init("REJECTED_OTHER_REASON", 11);

		private static readonly Result[] values_ = { NotAttempted, LockFailure, NoChange, New, Forced, FastForward, Rejected, RejectedCurrentBranch, IoFailure, Renamed, RejectedMissingObject, RejectedOtherReason };

		public static Result[] Values() {
			return (Result[])values_.Clone();
		}

		public static Result ValueOf(string name) {
			return (Result)Sharpen.Enum.ValueOf(typeof(Result), name);
		}
	}

	/// <summary>New value the caller wants this ref to have.</summary>
	private ObjectId newValue;

	/// <summary>Does this specification ask for forced updated (rewind/reset)?</summary>
	private bool force;

	/// <summary>Identity to record action as within the reflog.</summary>
	private PersonIdent refLogIdent;

	/// <summary>Message the caller wants included in the reflog.</summary>
	private string refLogMessage;

	/// <summary>Should the Result value be appended to <c>refLogMessage</c>.</summary>
	private bool refLogIncludeResult;

	/// <summary>
	/// Should reflogs be written even if the configured default for this ref is
	/// not to write it.
	/// </summary>
	private bool forceRefLog;

	/// <summary>Old value of the ref, obtained after we lock it.</summary>
	private ObjectId oldValue;

	/// <summary>If non-null, the value <c>oldValue</c> must have to continue.</summary>
	private ObjectId expValue;

	/// <summary>Result of the update operation.</summary>
	private RefUpdate.Result result = RefUpdate.Result.NotAttempted;

	/// <summary>Push certificate associated with this update.</summary>
	private global::NGit.Transport.PushCertificate pushCert;

	private readonly global::NGit.Ref @ref;

	/// <summary>
	/// Is this RefUpdate detaching a symbolic ref?
	///
	/// We need this info since this.ref will normally be peeled of in case of
	/// detaching a symbolic ref (HEAD for example).
	///
	/// Without this flag we cannot decide whether the ref has to be updated or
	/// not in case when it was a symbolic ref and the newValue == oldValue.
	/// </summary>
	private bool detachingSymbolicRef;

	private bool checkConflicting = true;

	/// <summary>Construct a new update operation for the reference.</summary>
	/// <param name="ref">the reference that will be updated by this operation.</param>
	/// <remarks>
	/// <c>ref.getObjectId()</c> will be used to seed <see cref="RefUpdate.OldObjectId"/>,
	/// which callers can use as part of their own update logic.
	/// </remarks>
	protected internal RefUpdate(global::NGit.Ref @ref) {
		this.@ref = @ref;
		oldValue = @ref.ObjectId;
		refLogMessage = "";
		//$NON-NLS-1$
	}

	/// <summary>Get the reference database this update modifies.</summary>
	/// <value>the reference database this update modifies.</value>
	public abstract global::NGit.RefDatabase RefDatabase { get; }

	/// <summary>Get the repository storing the database's objects.</summary>
	/// <value>the repository storing the database's objects.</value>
	protected internal abstract global::NGit.Repository Repository { get; }

	/// <summary>Try to acquire the lock on the reference.</summary>
	/// <param name="deref">
	/// true if the lock should be taken against the leaf level
	///            reference; false if it should be taken exactly against the
	///            current reference.
	/// </param>
	/// <returns>
	/// true if the lock was acquired and the reference is likely
	///         protected from concurrent modification; false if it failed.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// the lock couldn't be taken due to an unexpected storage
	///             failure, and not because of a concurrent update.
	/// </exception>
	/// <remarks>
	/// If the locking was successful the implementor must set the current
	/// identity value by calling <see cref="RefUpdate.SetOldObjectId"/>.
	/// </remarks>
	protected internal abstract bool TryLock(bool deref);

	/// <summary>Releases the lock taken by <see cref="RefUpdate.TryLock"/> if it succeeded.</summary>
	protected internal abstract void Unlock();

	/// <summary>Do update</summary>
	/// <param name="desiredResult">a <see cref="RefUpdate.Result"/> object.</param>
	/// <returns><c>result</c></returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal abstract RefUpdate.Result DoUpdate(RefUpdate.Result desiredResult);

	/// <summary>Do delete</summary>
	/// <param name="desiredResult">a <see cref="RefUpdate.Result"/> object.</param>
	/// <returns><c>result</c></returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal abstract RefUpdate.Result DoDelete(RefUpdate.Result desiredResult);

	/// <summary>Do link</summary>
	/// <param name="target">a <c>java.lang.String</c> object.</param>
	/// <returns><see cref="RefUpdate.Result.New"/> on success.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal abstract RefUpdate.Result DoLink(string target);

	/// <summary>Get the name of the ref this update will operate on.</summary>
	/// <value>name of underlying ref.</value>
	public virtual string Name => Ref.Name;

	/// <summary>Get the reference this update will create or modify.</summary>
	/// <value>the reference this update will create or modify.</value>
	public virtual global::NGit.Ref Ref => @ref;

	/// <summary>Get the new value the ref will be (or was) updated to.</summary>
	/// <value>new value. Null if the caller has not configured it.</value>
	public virtual ObjectId NewObjectId => newValue;

	/// <summary>Tells this RefUpdate that it is actually detaching a symbolic ref.</summary>
	public virtual void SetDetachingSymbolicRef() {
		detachingSymbolicRef = true;
	}

	/// <summary>Return whether this update is actually detaching a symbolic ref.</summary>
	/// <value>true if detaching a symref.</value>
	public virtual bool IsDetachingSymbolicRef => detachingSymbolicRef;

	/// <summary>Set the new value the ref will update to.</summary>
	/// <param name="id">the new value.</param>
	public virtual void SetNewObjectId(AnyObjectId id) {
		newValue = id.Copy();
	}

	/// <summary>
	/// Get the expected value of the ref after the lock is taken, but before
	/// update occurs.
	/// </summary>
	/// <value>
	/// the expected value of the ref after the lock is taken, but before
	///         update occurs. Null to avoid the compare and swap test. Use
	///         <see cref="ObjectId.ZeroId"/> to indicate
	///         expectation of a non-existant ref.
	/// </value>
	public virtual ObjectId ExpectedOldObjectId => expValue;

	/// <summary>
	/// Set the expected value of the ref after the lock is taken, but before
	/// update occurs.
	/// </summary>
	/// <param name="id">
	/// the expected value of the ref after the lock is taken, but
	///            before update occurs. Null to avoid the compare and swap test.
	///            Use <see cref="ObjectId.ZeroId"/> to indicate
	///            expectation of a non-existant ref.
	/// </param>
	public virtual void SetExpectedOldObjectId(AnyObjectId id) {
		expValue = id != null ? id.ToObjectId() : null;
	}

	/// <summary>Check if this update wants to forcefully change the ref.</summary>
	/// <value>true if this update should ignore merge tests.</value>
	public virtual bool IsForceUpdate {
		get {
			return force;
		}
		set {
			force = value;
		}
	}

	/// <summary>Get identity of the user making the change in the reflog.</summary>
	/// <value>identity of the user making the change in the reflog.</value>
	public virtual PersonIdent RefLogIdent => refLogIdent;

	/// <summary>Set the identity of the user appearing in the reflog.</summary>
	/// <param name="pi">
	/// identity of the user. If null the identity will be
	///            automatically determined based on the repository
	///            configuration.
	/// </param>
	/// <remarks>
	/// The timestamp portion of the identity is ignored. A new identity with the
	/// current timestamp will be created automatically when the update occurs
	/// and the log record is written.
	/// </remarks>
	public virtual void SetRefLogIdent(PersonIdent pi) {
		refLogIdent = pi;
	}

	/// <summary>Get the message to include in the reflog.</summary>
	/// <value>
	/// message the caller wants to include in the reflog; null if the
	///         update should not be logged.
	/// </value>
	public virtual string RefLogMessage => refLogMessage;

	/// <summary>Whether the ref log message should show the result.</summary>
	/// <value><c>true</c> if the ref log message should show the result.</value>
	protected internal virtual bool IsRefLogIncludingResult => refLogIncludeResult;

	/// <summary>Set the message to include in the reflog.</summary>
	/// <param name="msg">
	/// the message to describe this change. It may be null if
	///            appendStatus is null in order not to append to the reflog
	/// </param>
	/// <param name="appendStatus">
	/// true if the status of the ref change (fast-forward or
	///            forced-update) should be appended to the user supplied
	///            message.
	/// </param>
	/// <remarks>
	/// Repository implementations may limit which reflogs are written by default,
	/// based on the project configuration. If a repo is not configured to write
	/// logs for this ref by default, setting the message alone may have no effect.
	/// To indicate that the repo should write logs for this update in spite of
	/// configured defaults, use <see cref="RefUpdate.SetForceRefLog"/>.
	/// </remarks>
	public virtual void SetRefLogMessage(string msg, bool appendStatus) {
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
	public virtual void DisableRefLog() {
		refLogMessage = null;
		refLogIncludeResult = false;
	}

	/// <summary>Force writing a reflog for the updated ref.</summary>
	/// <param name="force">whether to force.</param>
	public virtual void SetForceRefLog(bool force) {
		forceRefLog = force;
	}

	/// <summary>Check whether the reflog should be written regardless of repo defaults.</summary>
	/// <value>whether force writing is enabled.</value>
	protected internal virtual bool IsForceRefLog => forceRefLog;

	/// <summary>The old value of the ref, prior to the update being attempted.</summary>
	/// <value>
	/// the value of the ref prior to the update being attempted; null if
	///         the updated has not been attempted yet.
	/// </value>
	/// <remarks>
	/// This value may differ before and after the update method. Initially it is
	/// populated with the value of the ref before the lock is taken, but the old
	/// value may change if someone else modified the ref between the time we
	/// last read it and when the ref was locked for update.
	/// </remarks>
	public virtual ObjectId OldObjectId => oldValue;

	/// <summary>Set the old value of the ref.</summary>
	/// <param name="old">the old value.</param>
	protected internal virtual void SetOldObjectId(ObjectId old) {
		oldValue = old;
	}

	/// <summary>Set a push certificate associated with this update.</summary>
	/// <param name="cert">push certificate, may be null.</param>
	/// <remarks>This usually includes a command to update this ref, but is not required to.</remarks>
	public virtual void SetPushCertificate(global::NGit.Transport.PushCertificate cert) {
		pushCert = cert;
	}

	/// <summary>Set the push certificate associated with this update.</summary>
	/// <value>push certificate, may be null.</value>
	/// <remarks>This usually includes a command to update this ref, but is not required to.</remarks>
	protected internal virtual global::NGit.Transport.PushCertificate PushCertificate => pushCert;

	/// <summary>Get the status of this update.</summary>
	/// <returns>the status of the update.</returns>
	/// <remarks>The same value that was previously returned from an update method.</remarks>
	public virtual RefUpdate.Result GetResult() {
		return result;
	}

	private void RequireCanDoUpdate() {
		if (newValue == null) {
			throw new System.InvalidOperationException(JGitText.Get().aNewObjectIdIsRequired);
		}
	}

	/// <summary>Force the ref to take the new value.</summary>
	/// <returns>the result status of the update.</returns>
	/// <exception cref="System.IO.IOException">an unexpected IO error occurred while writing changes.</exception>
	/// <remarks>
	/// This is just a convenient helper for setting the force flag, and as such
	/// the merge test is performed.
	/// </remarks>
	public virtual RefUpdate.Result ForceUpdate() {
		force = true;
		return Update();
	}

	/// <summary>Gracefully update the ref to the new value.</summary>
	/// <returns>the result status of the update.</returns>
	/// <exception cref="System.IO.IOException">an unexpected IO error occurred while writing changes.</exception>
	/// <remarks>
	/// <para>
	/// Merge test will be performed according to <see cref="RefUpdate.IsForceUpdate"/>.
	/// </para><para>
	/// This is the same as:
	///
	/// <code>
	/// return update(new RevWalk(getRepository()));
	/// </code></para>
	/// </remarks>
	public virtual RefUpdate.Result Update() {
		using (RevWalk rw = new RevWalk(Repository))
		{
			rw.RetainBody = false;
			return Update(rw);
		}
	}

	internal sealed class Store_1 : RefUpdate.Store {
		internal Store_1(RefUpdate outer_) {
			this.outer_ = outer_;
		}

		internal override RefUpdate.Result Execute(RefUpdate.Result status) {
			if (status == RefUpdate.Result.NoChange) {
				return status;
			}
			return outer_.DoUpdate(status);
		}

		internal readonly RefUpdate outer_;
	}

	/// <summary>Gracefully update the ref to the new value.</summary>
	/// <param name="walk">
	/// a RevWalk instance this update command can borrow to perform
	///            the merge test. The walk will be reset to perform the test.
	/// </param>
	/// <returns>the result status of the update.</returns>
	/// <exception cref="System.IO.IOException">an unexpected IO error occurred while writing changes.</exception>
	/// <remarks>Merge test will be performed according to <see cref="RefUpdate.IsForceUpdate"/>.</remarks>
	public virtual RefUpdate.Result Update(RevWalk walk) {
		RequireCanDoUpdate();
		try {
			return result = UpdateImpl(walk, new Store_1(this));
		}
		catch (System.IO.IOException x) {
			result = RefUpdate.Result.IoFailure;
			throw x;
		}
	}

	/// <summary>Delete the ref.</summary>
	/// <returns>the result status of the delete.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// This is the same as:
	///
	/// <code>
	/// return delete(new RevWalk(getRepository()));
	/// </code>
	/// </remarks>
	public virtual RefUpdate.Result Delete() {
		using (RevWalk rw = new RevWalk(Repository))
		{
			rw.RetainBody = false;
			return Delete(rw);
		}
	}

	internal sealed class Store_2 : RefUpdate.Store {
		internal Store_2(RefUpdate outer_) {
			this.outer_ = outer_;
		}

		internal override RefUpdate.Result Execute(RefUpdate.Result status) {
			return outer_.DoDelete(status);
		}

		internal readonly RefUpdate outer_;
	}

	/// <summary>Delete the ref.</summary>
	/// <param name="walk">
	/// a RevWalk instance this delete command can borrow to perform
	///            the merge test. The walk will be reset to perform the test.
	/// </param>
	/// <returns>the result status of the delete.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual RefUpdate.Result Delete(RevWalk walk) {
		string myName = detachingSymbolicRef ? Ref.Name : Ref.Leaf.Name;
		if (myName.StartsWithOrdinal(Constants.RHeads) && !Repository.IsBare) {
			// Don't allow the currently checked out branch to be deleted.
			global::NGit.Ref head = RefDatabase.ExactRef(Constants.Head);
			while (head != null && head.IsSymbolic) {
				head = head.Target;
				if (myName.Equals(head.Name)) {
					return result = RefUpdate.Result.RejectedCurrentBranch;
				}
			}
		}
		try {
			return result = UpdateImpl(walk, new Store_2(this));
		}
		catch (System.IO.IOException x) {
			result = RefUpdate.Result.IoFailure;
			throw x;
		}
	}

	/// <summary>Replace this reference with a symbolic reference to another reference.</summary>
	/// <param name="target">
	/// name of the new target for this reference. The new target name
	///            must be absolute, so it must begin with <c>refs/</c>.
	/// </param>
	/// <returns>
	/// <see cref="RefUpdate.Result.New"/> or
	///         <see cref="RefUpdate.Result.Forced"/> on success.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// This exact reference (not its traversed leaf) is replaced with a symbolic
	/// reference to the requested name.
	/// </remarks>
	public virtual RefUpdate.Result Link(string target) {
		if (!target.StartsWithOrdinal(Constants.RRefs)) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().illegalArgumentNotA, Constants.RRefs));
		}
		if (!global::NGit.Repository.IsValidRefName(target)) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidRefName, target));
		}
		if (checkConflicting && RefDatabase.IsNameConflicting(Name)) {
			return RefUpdate.Result.LockFailure;
		}
		try {
			if (!TryLock(false)) {
				return RefUpdate.Result.LockFailure;
			}
			global::NGit.Ref old = RefDatabase.ExactRef(Name);
			if (old != null && old.IsSymbolic) {
				global::NGit.Ref dst = old.Target;
				if (target.Equals(dst.Name)) {
					return result = RefUpdate.Result.NoChange;
				}
			}
			if (old != null && old.ObjectId != null) {
				SetOldObjectId(old.ObjectId);
			}
			global::NGit.Ref dst_1 = RefDatabase.ExactRef(target);
			if (dst_1 != null && dst_1.ObjectId != null) {
				SetNewObjectId(dst_1.ObjectId);
			}
			return result = DoLink(target);
		}
		catch (System.IO.IOException x) {
			result = RefUpdate.Result.IoFailure;
			throw x;
		}
		finally {
			Unlock();
		}
	}

	private RefUpdate.Result UpdateImpl(RevWalk walk, RefUpdate.Store store) {
		RevObject newObj;
		RevObject oldObj;
		// don't make expensive conflict check if this is an existing Ref
		if (oldValue == null && checkConflicting && RefDatabase.IsNameConflicting(Name)) {
			return RefUpdate.Result.LockFailure;
		}
		try {
			// If we're detaching a symbolic reference, we should update the reference
			// itself. Otherwise, we will update the leaf reference, which should be
			// an ObjectIdRef.
			if (!TryLock(!detachingSymbolicRef)) {
				return RefUpdate.Result.LockFailure;
			}
			if (expValue != null) {
				ObjectId o;
				o = oldValue != null ? oldValue : ObjectId.ZeroId();
				if (!AnyObjectId.IsEqual(expValue, o)) {
					return RefUpdate.Result.LockFailure;
				}
			}
			try {
				newObj = SafeParseNew(walk, newValue);
			}
			catch (MissingObjectException e) {
				return RefUpdate.Result.RejectedMissingObject;
			}
			if (oldValue == null) {
				return store.Execute(RefUpdate.Result.New);
			}
			oldObj = SafeParseOld(walk, oldValue);
			if (References.IsSameObject<RevObject>(newObj, oldObj) && !detachingSymbolicRef) {
				return store.Execute(RefUpdate.Result.NoChange);
			}
			if (IsForceUpdate) {
				return store.Execute(RefUpdate.Result.Forced);
			}
			if (newObj is RevCommit && oldObj is RevCommit) {
				if (walk.IsMergedInto((RevCommit)oldObj, (RevCommit)newObj)) {
					return store.Execute(RefUpdate.Result.FastForward);
				}
			}
			return RefUpdate.Result.Rejected;
		}
		finally {
			Unlock();
		}
	}

	/// <summary>
	/// Enable/disable the check for conflicting ref names. By default conflicts
	/// are checked explicitly.
	/// </summary>
	/// <param name="check">whether to enable the check for conflicting ref names.</param>
	public virtual void SetCheckConflicting(bool check) {
		checkConflicting = check;
	}

	private static RevObject SafeParseNew(RevWalk rw, AnyObjectId newId) {
		if (newId == null || ObjectId.ZeroId().Equals(newId)) {
			return null;
		}
		return rw.ParseAny(newId);
	}

	private static RevObject SafeParseOld(RevWalk rw, AnyObjectId oldId) {
		try {
			return oldId != null ? rw.ParseAny(oldId) : null;
		}
		catch (MissingObjectException e) {
			// We can expect some old objects to be missing, like if we are trying to
			// force a deletion of a branch and the object it points to has been
			// pruned from the database due to freak corruption accidents (it happens
			// with 'git new-work-dir').
			return null;
		}
	}

	/// <summary>
	/// Handle the abstraction of storing a ref update. This is because both
	/// updating and deleting of a ref have merge testing in common.
	/// </summary>
	internal abstract class Store {
		internal abstract RefUpdate.Result Execute(RefUpdate.Result status);
	}
}
