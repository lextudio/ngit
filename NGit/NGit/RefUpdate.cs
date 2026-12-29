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
using PushCertificate = NGit.Transport.PushCertificate;
using References = NGit.Util.References;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Creates, updates or deletes any reference.
 */
public abstract class RefUpdate {
	/*
	 * Status of an update request.
	 * <p>
	 * New values may be added to this enum in the future. Callers may assume that
	 * unknown values are failures, and may generally treat them the same as
	 * {@link #REJECTED_OTHER_REASON}.
	 */
	public class Result : Sharpen.Enum {
		/* The ref update/delete has not been attempted by the caller. */
		public static readonly Result NOT_ATTEMPTED = (Result)new Result().Init("NOT_ATTEMPTED", 0);

		/*
		 * The ref could not be locked for update/delete.
		 * <p>
		 * This is generally a transient failure and is usually caused by
		 * another process trying to access the ref at the same time as this
		 * process was trying to update it. It is possible a future operation
		 * will be successful.
		 */
		public static readonly Result LOCK_FAILURE = (Result)new Result().Init("LOCK_FAILURE", 1);

		/*
		 * Same value already stored.
		 * <p>
		 * Both the old value and the new value are identical. No change was
		 * necessary for an update. For delete the branch is removed.
		 */
		public static readonly Result NO_CHANGE = (Result)new Result().Init("NO_CHANGE", 2);

		/*
		 * The ref was created locally for an update, but ignored for delete.
		 * <p>
		 * The ref did not exist when the update started, but it was created
		 * successfully with the new value.
		 */
		public static readonly Result NEW = (Result)new Result().Init("NEW", 3);

		/*
		 * The ref had to be forcefully updated/deleted.
		 * <p>
		 * The ref already existed but its old value was not fully merged into
		 * the new value. The configuration permitted a forced update to take
		 * place, so ref now contains the new value. History associated with the
		 * objects not merged may no longer be reachable.
		 */
		public static readonly Result FORCED = (Result)new Result().Init("FORCED", 4);

		/*
		 * The ref was updated/deleted in a fast-forward way.
		 * <p>
		 * The tracking ref already existed and its old value was fully merged
		 * into the new value. No history was made unreachable.
		 */
		public static readonly Result FAST_FORWARD = (Result)new Result().Init("FAST_FORWARD", 5);

		/*
		 * Not a fast-forward and not stored.
		 * <p>
		 * The tracking ref already existed but its old value was not fully
		 * merged into the new value. The configuration did not allow a forced
		 * update/delete to take place, so ref still contains the old value. No
		 * previous history was lost.
		 * <p>
		 * <em>Note:</em> Despite the general name, this result only refers to the
		 * non-fast-forward case. For more general errors, see {@link
		 * #REJECTED_OTHER_REASON}.
		 */
		public static readonly Result REJECTED = (Result)new Result().Init("REJECTED", 6);

		/*
		 * Rejected because trying to delete the current branch.
		 * <p>
		 * Has no meaning for update.
		 */
		public static readonly Result REJECTED_CURRENT_BRANCH = (Result)new Result().Init("REJECTED_CURRENT_BRANCH", 7);

		/*
		 * The ref was probably not updated/deleted because of I/O error.
		 * <p>
		 * Unexpected I/O error occurred when writing new ref. Such error may
		 * result in uncertain state, but most probably ref was not updated.
		 * <p>
		 * This kind of error doesn't include {@link #LOCK_FAILURE}, which is a
		 * different case.
		 */
		public static readonly Result IO_FAILURE = (Result)new Result().Init("IO_FAILURE", 8);

		/*
		 * The ref was renamed from another name
		 */
		public static readonly Result RENAMED = (Result)new Result().Init("RENAMED", 9);

		/*
		 * One or more objects aren't in the repository.
		 * <p>
		 * This is severe indication of either repository corruption on the
		 * server side, or a bug in the client wherein the client did not supply
		 * all required objects during the pack transfer.
		 *
		 * @since 4.9
		 */
		public static readonly Result REJECTED_MISSING_OBJECT = (Result)new Result().Init("REJECTED_MISSING_OBJECT", 10);

		/*
		 * Rejected for some other reason not covered by another enum value.
		 *
		 * @since 4.9
		 */
		public static readonly Result REJECTED_OTHER_REASON = (Result)new Result().Init("REJECTED_OTHER_REASON", 11);

		private static readonly Result[] values_ = { NOT_ATTEMPTED, LOCK_FAILURE, NO_CHANGE, NEW, FORCED, FAST_FORWARD, REJECTED, REJECTED_CURRENT_BRANCH, IO_FAILURE, RENAMED, REJECTED_MISSING_OBJECT, REJECTED_OTHER_REASON };

		public static Result[] Values() {
			return (Result[])values_.Clone();
		}

		public static Result ValueOf(string name) {
			return (Result)Sharpen.Enum.ValueOf(typeof(Result), name);
		}
	}

	/* New value the caller wants this ref to have. */
	private ObjectId newValue;

	/* Does this specification ask for forced updated (rewind/reset)? */
	private bool force;

	/* Identity to record action as within the reflog. */
	private PersonIdent refLogIdent;

	/* Message the caller wants included in the reflog. */
	private string refLogMessage;

	/* Should the Result value be appended to {@link #refLogMessage}. */
	private bool refLogIncludeResult;

	/*
	 * Should reflogs be written even if the configured default for this ref is
	 * not to write it.
	 */
	private bool forceRefLog;

	/* Old value of the ref, obtained after we lock it. */
	private ObjectId oldValue;

	/* If non-null, the value {@link #oldValue} must have to continue. */
	private ObjectId expValue;

	/* Result of the update operation. */
	private RefUpdate.Result result = RefUpdate.Result.NOT_ATTEMPTED;

	/* Push certificate associated with this update. */
	private PushCertificate pushCert;

	private readonly Ref @ref;

	/*
	 * Is this RefUpdate detaching a symbolic ref?
	 *
	 * We need this info since this.ref will normally be peeled of in case of
	 * detaching a symbolic ref (HEAD for example).
	 *
	 * Without this flag we cannot decide whether the ref has to be updated or
	 * not in case when it was a symbolic ref and the newValue == oldValue.
	 */
	private bool detachingSymbolicRef;

	private bool checkConflicting = true;

	/*
	 * Construct a new update operation for the reference.
	 * <p>
	 * {@code ref.getObjectId()} will be used to seed {@link #getOldObjectId()},
	 * which callers can use as part of their own update logic.
	 *
	 * @param ref
	 *            the reference that will be updated by this operation.
	 */
	protected internal RefUpdate(Ref @ref) {
		this.@ref = @ref;
		oldValue = @ref.GetObjectId();
		refLogMessage = "";
		//$NON-NLS-1$
	}

	/*
	 * Get the reference database this update modifies.
	 *
	 * @return the reference database this update modifies.
	 */
	public abstract RefDatabase GetRefDatabase();

	/*
	 * Get the repository storing the database's objects.
	 *
	 * @return the repository storing the database's objects.
	 */
	protected internal abstract Repository GetRepository();

	/*
	 * Try to acquire the lock on the reference.
	 * <p>
	 * If the locking was successful the implementor must set the current
	 * identity value by calling {@link #setOldObjectId(ObjectId)}.
	 *
	 * @param deref
	 *            true if the lock should be taken against the leaf level
	 *            reference; false if it should be taken exactly against the
	 *            current reference.
	 * @return true if the lock was acquired and the reference is likely
	 *         protected from concurrent modification; false if it failed.
	 * @throws java.io.IOException
	 *             the lock couldn't be taken due to an unexpected storage
	 *             failure, and not because of a concurrent update.
	 */
	protected internal abstract bool TryLock(bool deref);

	/*
	 * Releases the lock taken by {@link #tryLock} if it succeeded.
	 */
	protected internal abstract void Unlock();

	/*
	 * Do update
	 *
	 * @param desiredResult
	 *            a {@link org.eclipse.jgit.lib.RefUpdate.Result} object.
	 * @return {@code result}
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal abstract RefUpdate.Result DoUpdate(RefUpdate.Result desiredResult);

	/*
	 * Do delete
	 *
	 * @param desiredResult
	 *            a {@link org.eclipse.jgit.lib.RefUpdate.Result} object.
	 * @return {@code result}
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal abstract RefUpdate.Result DoDelete(RefUpdate.Result desiredResult);

	/*
	 * Do link
	 *
	 * @param target
	 *            a {@link java.lang.String} object.
	 * @return {@link org.eclipse.jgit.lib.RefUpdate.Result#NEW} on success.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal abstract RefUpdate.Result DoLink(string target);

	/*
	 * Get the name of the ref this update will operate on.
	 *
	 * @return name of underlying ref.
	 */
	public virtual string GetName() {
		return GetRef().GetName();
	}

	/*
	 * Get the reference this update will create or modify.
	 *
	 * @return the reference this update will create or modify.
	 */
	public virtual Ref GetRef() {
		return @ref;
	}

	/*
	 * Get the new value the ref will be (or was) updated to.
	 *
	 * @return new value. Null if the caller has not configured it.
	 */
	public virtual ObjectId GetNewObjectId() {
		return newValue;
	}

	/*
	 * Tells this RefUpdate that it is actually detaching a symbolic ref.
	 */
	public virtual void SetDetachingSymbolicRef() {
		detachingSymbolicRef = true;
	}

	/*
	 * Return whether this update is actually detaching a symbolic ref.
	 *
	 * @return true if detaching a symref.
	 * @since 4.9
	 */
	public virtual bool IsDetachingSymbolicRef() {
		return detachingSymbolicRef;
	}

	/*
	 * Set the new value the ref will update to.
	 *
	 * @param id
	 *            the new value.
	 */
	public virtual void SetNewObjectId(AnyObjectId id) {
		newValue = id.Copy();
	}

	/*
	 * Get the expected value of the ref after the lock is taken, but before
	 * update occurs.
	 *
	 * @return the expected value of the ref after the lock is taken, but before
	 *         update occurs. Null to avoid the compare and swap test. Use
	 *         {@link org.eclipse.jgit.lib.ObjectId#zeroId()} to indicate
	 *         expectation of a non-existant ref.
	 */
	public virtual ObjectId GetExpectedOldObjectId() {
		return expValue;
	}

	/*
	 * Set the expected value of the ref after the lock is taken, but before
	 * update occurs.
	 *
	 * @param id
	 *            the expected value of the ref after the lock is taken, but
	 *            before update occurs. Null to avoid the compare and swap test.
	 *            Use {@link org.eclipse.jgit.lib.ObjectId#zeroId()} to indicate
	 *            expectation of a non-existant ref.
	 */
	public virtual void SetExpectedOldObjectId(AnyObjectId id) {
		expValue = id != null ? id.ToObjectId() : null;
	}

	/*
	 * Check if this update wants to forcefully change the ref.
	 *
	 * @return true if this update should ignore merge tests.
	 */
	public virtual bool IsForceUpdate() {
		return force;
	}

	/*
	 * Set if this update wants to forcefully change the ref.
	 *
	 * @param b
	 *            true if this update should ignore merge tests.
	 */
	public virtual void SetForceUpdate(bool b) {
		force = b;
	}

	/*
	 * Get identity of the user making the change in the reflog.
	 *
	 * @return identity of the user making the change in the reflog.
	 */
	public virtual PersonIdent GetRefLogIdent() {
		return refLogIdent;
	}

	/*
	 * Set the identity of the user appearing in the reflog.
	 * <p>
	 * The timestamp portion of the identity is ignored. A new identity with the
	 * current timestamp will be created automatically when the update occurs
	 * and the log record is written.
	 *
	 * @param pi
	 *            identity of the user. If null the identity will be
	 *            automatically determined based on the repository
	 *            configuration.
	 */
	public virtual void SetRefLogIdent(PersonIdent pi) {
		refLogIdent = pi;
	}

	/*
	 * Get the message to include in the reflog.
	 *
	 * @return message the caller wants to include in the reflog; null if the
	 *         update should not be logged.
	 */
	public virtual string GetRefLogMessage() {
		return refLogMessage;
	}

	/*
	 * Whether the ref log message should show the result.
	 *
	 * @return {@code true} if the ref log message should show the result.
	 */
	protected internal virtual bool IsRefLogIncludingResult() {
		return refLogIncludeResult;
	}

	/*
	 * Set the message to include in the reflog.
	 * <p>
	 * Repository implementations may limit which reflogs are written by default,
	 * based on the project configuration. If a repo is not configured to write
	 * logs for this ref by default, setting the message alone may have no effect.
	 * To indicate that the repo should write logs for this update in spite of
	 * configured defaults, use {@link #setForceRefLog(boolean)}.
	 *
	 * @param msg
	 *            the message to describe this change. It may be null if
	 *            appendStatus is null in order not to append to the reflog
	 * @param appendStatus
	 *            true if the status of the ref change (fast-forward or
	 *            forced-update) should be appended to the user supplied
	 *            message.
	 */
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

	/*
	 * Don't record this update in the ref's associated reflog.
	 */
	public virtual void DisableRefLog() {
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
		forceRefLog = force;
	}

	/*
	 * Check whether the reflog should be written regardless of repo defaults.
	 *
	 * @return whether force writing is enabled.
	 * @since 4.9
	 */
	protected internal virtual bool IsForceRefLog() {
		return forceRefLog;
	}

	/*
	 * The old value of the ref, prior to the update being attempted.
	 * <p>
	 * This value may differ before and after the update method. Initially it is
	 * populated with the value of the ref before the lock is taken, but the old
	 * value may change if someone else modified the ref between the time we
	 * last read it and when the ref was locked for update.
	 *
	 * @return the value of the ref prior to the update being attempted; null if
	 *         the updated has not been attempted yet.
	 */
	public virtual ObjectId GetOldObjectId() {
		return oldValue;
	}

	/*
	 * Set the old value of the ref.
	 *
	 * @param old
	 *            the old value.
	 */
	protected internal virtual void SetOldObjectId(ObjectId old) {
		oldValue = old;
	}

	/*
	 * Set a push certificate associated with this update.
	 * <p>
	 * This usually includes a command to update this ref, but is not required to.
	 *
	 * @param cert
	 *            push certificate, may be null.
	 * @since 4.1
	 */
	public virtual void SetPushCertificate(PushCertificate cert) {
		pushCert = cert;
	}

	/*
	 * Set the push certificate associated with this update.
	 * <p>
	 * This usually includes a command to update this ref, but is not required to.
	 *
	 * @return push certificate, may be null.
	 * @since 4.1
	 */
	protected internal virtual PushCertificate GetPushCertificate() {
		return pushCert;
	}

	/*
	 * Get the status of this update.
	 * <p>
	 * The same value that was previously returned from an update method.
	 *
	 * @return the status of the update.
	 */
	public virtual RefUpdate.Result GetResult() {
		return result;
	}

	private void RequireCanDoUpdate() {
		if (newValue == null) {
			throw new System.InvalidOperationException(JGitText.Get().aNewObjectIdIsRequired);
		}
	}

	/*
	 * Force the ref to take the new value.
	 * <p>
	 * This is just a convenient helper for setting the force flag, and as such
	 * the merge test is performed.
	 *
	 * @return the result status of the update.
	 * @throws java.io.IOException
	 *             an unexpected IO error occurred while writing changes.
	 */
	public virtual RefUpdate.Result ForceUpdate() {
		force = true;
		return Update();
	}

	/*
	 * Gracefully update the ref to the new value.
	 * <p>
	 * Merge test will be performed according to {@link #isForceUpdate()}.
	 * <p>
	 * This is the same as:
	 *
	 * <pre>
	 * return update(new RevWalk(getRepository()));
	 * </pre>
	 *
	 * @return the result status of the update.
	 * @throws java.io.IOException
	 *             an unexpected IO error occurred while writing changes.
	 */
	public virtual RefUpdate.Result Update() {
		using (RevWalk rw = new RevWalk(GetRepository()))
		{
			rw.SetRetainBody(false);
			return Update(rw);
		}
	}

	internal sealed class Store_1 : RefUpdate.Store {
		internal Store_1(RefUpdate outer_) {
			this.outer_ = outer_;
		}

		internal override RefUpdate.Result Execute(RefUpdate.Result status) {
			if (status == RefUpdate.Result.NO_CHANGE) {
				return status;
			}
			return outer_.DoUpdate(status);
		}

		internal readonly RefUpdate outer_;
	}

	/*
	 * Gracefully update the ref to the new value.
	 * <p>
	 * Merge test will be performed according to {@link #isForceUpdate()}.
	 *
	 * @param walk
	 *            a RevWalk instance this update command can borrow to perform
	 *            the merge test. The walk will be reset to perform the test.
	 * @return the result status of the update.
	 * @throws java.io.IOException
	 *             an unexpected IO error occurred while writing changes.
	 */
	public virtual RefUpdate.Result Update(RevWalk walk) {
		RequireCanDoUpdate();
		try {
			return result = UpdateImpl(walk, new Store_1(this));
		}
		catch (System.IO.IOException x) {
			result = RefUpdate.Result.IO_FAILURE;
			throw x;
		}
	}

	/*
	 * Delete the ref.
	 * <p>
	 * This is the same as:
	 *
	 * <pre>
	 * return delete(new RevWalk(getRepository()));
	 * </pre>
	 *
	 * @return the result status of the delete.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual RefUpdate.Result Delete() {
		using (RevWalk rw = new RevWalk(GetRepository()))
		{
			rw.SetRetainBody(false);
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

	/*
	 * Delete the ref.
	 *
	 * @param walk
	 *            a RevWalk instance this delete command can borrow to perform
	 *            the merge test. The walk will be reset to perform the test.
	 * @return the result status of the delete.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual RefUpdate.Result Delete(RevWalk walk) {
		string myName = detachingSymbolicRef ? GetRef().GetName() : GetRef().GetLeaf().GetName();
		if (myName.StartsWithOrdinal(Constants.R_HEADS) && !GetRepository().IsBare()) {
			// Don't allow the currently checked out branch to be deleted.
			Ref head = GetRefDatabase().ExactRef(Constants.HEAD);
			while (head != null && head.IsSymbolic()) {
				head = head.GetTarget();
				if (myName.Equals(head.GetName())) {
					return result = RefUpdate.Result.REJECTED_CURRENT_BRANCH;
				}
			}
		}
		try {
			return result = UpdateImpl(walk, new Store_2(this));
		}
		catch (System.IO.IOException x) {
			result = RefUpdate.Result.IO_FAILURE;
			throw x;
		}
	}

	/*
	 * Replace this reference with a symbolic reference to another reference.
	 * <p>
	 * This exact reference (not its traversed leaf) is replaced with a symbolic
	 * reference to the requested name.
	 *
	 * @param target
	 *            name of the new target for this reference. The new target name
	 *            must be absolute, so it must begin with {@code refs/}.
	 * @return {@link org.eclipse.jgit.lib.RefUpdate.Result#NEW} or
	 *         {@link org.eclipse.jgit.lib.RefUpdate.Result#FORCED} on success.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual RefUpdate.Result Link(string target) {
		if (!target.StartsWithOrdinal(Constants.R_REFS)) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().illegalArgumentNotA, Constants.R_REFS));
		}
		if (!Repository.IsValidRefName(target)) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidRefName, target));
		}
		if (checkConflicting && GetRefDatabase().IsNameConflicting(GetName())) {
			return RefUpdate.Result.LOCK_FAILURE;
		}
		try {
			if (!TryLock(false)) {
				return RefUpdate.Result.LOCK_FAILURE;
			}
			Ref old = GetRefDatabase().ExactRef(GetName());
			if (old != null && old.IsSymbolic()) {
				Ref dst = old.GetTarget();
				if (target.Equals(dst.GetName())) {
					return result = RefUpdate.Result.NO_CHANGE;
				}
			}
			if (old != null && old.GetObjectId() != null) {
				SetOldObjectId(old.GetObjectId());
			}
			Ref dst_1 = GetRefDatabase().ExactRef(target);
			if (dst_1 != null && dst_1.GetObjectId() != null) {
				SetNewObjectId(dst_1.GetObjectId());
			}
			return result = DoLink(target);
		}
		catch (System.IO.IOException x) {
			result = RefUpdate.Result.IO_FAILURE;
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
		if (oldValue == null && checkConflicting && GetRefDatabase().IsNameConflicting(GetName())) {
			return RefUpdate.Result.LOCK_FAILURE;
		}
		try {
			// If we're detaching a symbolic reference, we should update the reference
			// itself. Otherwise, we will update the leaf reference, which should be
			// an ObjectIdRef.
			if (!TryLock(!detachingSymbolicRef)) {
				return RefUpdate.Result.LOCK_FAILURE;
			}
			if (expValue != null) {
				ObjectId o;
				o = oldValue != null ? oldValue : ObjectId.ZeroId();
				if (!AnyObjectId.IsEqual(expValue, o)) {
					return RefUpdate.Result.LOCK_FAILURE;
				}
			}
			try {
				newObj = SafeParseNew(walk, newValue);
			}
			catch (MissingObjectException e) {
				return RefUpdate.Result.REJECTED_MISSING_OBJECT;
			}
			if (oldValue == null) {
				return store.Execute(RefUpdate.Result.NEW);
			}
			oldObj = SafeParseOld(walk, oldValue);
			if (References.IsSameObject<RevObject>(newObj, oldObj) && !detachingSymbolicRef) {
				return store.Execute(RefUpdate.Result.NO_CHANGE);
			}
			if (IsForceUpdate()) {
				return store.Execute(RefUpdate.Result.FORCED);
			}
			if (newObj is RevCommit && oldObj is RevCommit) {
				if (walk.IsMergedInto((RevCommit)oldObj, (RevCommit)newObj)) {
					return store.Execute(RefUpdate.Result.FAST_FORWARD);
				}
			}
			return RefUpdate.Result.REJECTED;
		}
		finally {
			Unlock();
		}
	}

	/*
	 * Enable/disable the check for conflicting ref names. By default conflicts
	 * are checked explicitly.
	 *
	 * @param check
	 *            whether to enable the check for conflicting ref names.
	 * @since 3.0
	 */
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

	/*
	 * Handle the abstraction of storing a ref update. This is because both
	 * updating and deleting of a ref have merge testing in common.
	 */
	internal abstract class Store {
		internal abstract RefUpdate.Result Execute(RefUpdate.Result status);
	}
}
