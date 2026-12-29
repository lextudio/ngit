/*
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Represent request and status of a remote ref update. Specification is
 * provided by client, while status is handled by
 * {@link org.eclipse.jgit.transport.PushProcess} class, being read-only for
 * client.
 * <p>
 * Client can create instances of this class directly, basing on user
 * specification and advertised refs
 * ({@link org.eclipse.jgit.transport.Connection} or through
 * {@link org.eclipse.jgit.transport.Transport} helper methods. Apply this
 * specification on remote repository using
 * {@link org.eclipse.jgit.transport.Transport#push(org.eclipse.jgit.lib.ProgressMonitor, java.util.Collection)}
 * method.
 * </p>
 */
public class RemoteRefUpdate {
	/*
	 * Represent current status of a remote ref update.
	 */
	public class Status : Sharpen.Enum {
		/*
		 * Push process hasn't yet attempted to update this ref. This is the
		 * default status, prior to push process execution.
		 */
		public static readonly Status NOT_ATTEMPTED = (Status)new Status().Init("NOT_ATTEMPTED", 0);

		/*
		 * Remote ref was up to date, there was no need to update anything.
		 */
		public static readonly Status UP_TO_DATE = (Status)new Status().Init("UP_TO_DATE", 1);

		/*
		 * Remote ref update was rejected, as it would cause non fast-forward
		 * update.
		 */
		public static readonly Status REJECTED_NONFASTFORWARD = (Status)new Status().Init("REJECTED_NONFASTFORWARD", 2);

		/*
		 * Remote ref update was rejected, because remote side doesn't
		 * support/allow deleting refs.
		 */
		public static readonly Status REJECTED_NODELETE = (Status)new Status().Init("REJECTED_NODELETE", 3);

		/*
		 * Remote ref update was rejected, because old object id on remote
		 * repository wasn't the same as defined expected old object.
		 */
		public static readonly Status REJECTED_REMOTE_CHANGED = (Status)new Status().Init("REJECTED_REMOTE_CHANGED", 4);

		/*
		 * Remote ref update was rejected for other reason, possibly described
		 * in {@link RemoteRefUpdate#getMessage()}.
		 */
		public static readonly Status REJECTED_OTHER_REASON = (Status)new Status().Init("REJECTED_OTHER_REASON", 5);

		/*
		 * Remote ref didn't exist. Can occur on delete request of a non
		 * existing ref.
		 */
		public static readonly Status NON_EXISTING = (Status)new Status().Init("NON_EXISTING", 6);

		/*
		 * Push process is awaiting update report from remote repository. This
		 * is a temporary state or state after critical error in push process.
		 */
		public static readonly Status AWAITING_REPORT = (Status)new Status().Init("AWAITING_REPORT", 7);

		/*
		 * Remote ref was successfully updated.
		 */
		public static readonly Status OK = (Status)new Status().Init("OK", 8);

		private static readonly Status[] values_ = { NOT_ATTEMPTED, UP_TO_DATE, REJECTED_NONFASTFORWARD, REJECTED_NODELETE, REJECTED_REMOTE_CHANGED, REJECTED_OTHER_REASON, NON_EXISTING, AWAITING_REPORT, OK };

		public static Status[] Values() {
			return (Status[])values_.Clone();
		}

		public static Status ValueOf(string name) {
			return (Status)Sharpen.Enum.ValueOf(typeof(Status), name);
		}
	}

	private ObjectId expectedOldObjectId;

	private readonly ObjectId newObjectId;

	private readonly string remoteName;

	private readonly TrackingRefUpdate trackingRefUpdate;

	private readonly string srcRef;

	private readonly bool forceUpdate;

	private RemoteRefUpdate.Status status;

	private bool fastForward;

	private string message;

	private readonly Repository localDb;

	private RefUpdate localUpdate;

	/*
	 * If set, the RemoteRefUpdate is a placeholder for the "matching" RefSpec
	 * to be expanded after the advertisements have been received in a push.
	 */
	private Collection<RefSpec> fetchSpecs;

	/*
	 * Construct remote ref update request by providing an update specification.
	 * Object is created with default
	 * {@link org.eclipse.jgit.transport.RemoteRefUpdate.Status#NOT_ATTEMPTED}
	 * status and no message.
	 *
	 * @param localDb
	 *            local repository to push from.
	 * @param srcRef
	 *            source revision - any string resolvable by
	 *            {@link org.eclipse.jgit.lib.Repository#resolve(String)}. This
	 *            resolves to the new object that the caller want remote ref to
	 *            be after update. Use null or
	 *            {@link org.eclipse.jgit.lib.ObjectId#zeroId()} string for
	 *            delete request.
	 * @param remoteName
	 *            full name of a remote ref to update, e.g. "refs/heads/master"
	 *            (no wildcard, no short name).
	 * @param forceUpdate
	 *            true when caller want remote ref to be updated regardless
	 *            whether it is fast-forward update (old object is ancestor of
	 *            new object).
	 * @param localName
	 *            optional full name of a local stored tracking branch, to
	 *            update after push, e.g. "refs/remotes/zawir/dirty" (no
	 *            wildcard, no short name); null if no local tracking branch
	 *            should be updated.
	 * @param expectedOldObjectId
	 *            optional object id that caller is expecting, requiring to be
	 *            advertised by remote side before update; update will take
	 *            place ONLY if remote side advertise exactly this expected id;
	 *            null if caller doesn't care what object id remote side
	 *            advertise. Use {@link org.eclipse.jgit.lib.ObjectId#zeroId()}
	 *            when expecting no remote ref with this name.
	 * @throws java.io.IOException
	 *             when I/O error occurred during creating
	 *             {@link org.eclipse.jgit.transport.TrackingRefUpdate} for
	 *             local tracking branch or srcRef can't be resolved to any
	 *             object.
	 * @throws java.lang.IllegalArgumentException
	 *             if some required parameter was null
	 */
	public RemoteRefUpdate(Repository localDb, string srcRef, string remoteName, bool forceUpdate, string localName, ObjectId expectedOldObjectId) : this(localDb, srcRef, srcRef != null ? localDb.Resolve(srcRef) : ObjectId.ZeroId(), remoteName, forceUpdate, localName, expectedOldObjectId) {
	}

	/*
	 * Construct remote ref update request by providing an update specification.
	 * Object is created with default
	 * {@link org.eclipse.jgit.transport.RemoteRefUpdate.Status#NOT_ATTEMPTED}
	 * status and no message.
	 *
	 * @param localDb
	 *            local repository to push from.
	 * @param srcRef
	 *            source revision. Use null to delete.
	 * @param remoteName
	 *            full name of a remote ref to update, e.g. "refs/heads/master"
	 *            (no wildcard, no short name).
	 * @param forceUpdate
	 *            true when caller want remote ref to be updated regardless
	 *            whether it is fast-forward update (old object is ancestor of
	 *            new object).
	 * @param localName
	 *            optional full name of a local stored tracking branch, to
	 *            update after push, e.g. "refs/remotes/zawir/dirty" (no
	 *            wildcard, no short name); null if no local tracking branch
	 *            should be updated.
	 * @param expectedOldObjectId
	 *            optional object id that caller is expecting, requiring to be
	 *            advertised by remote side before update; update will take
	 *            place ONLY if remote side advertise exactly this expected id;
	 *            null if caller doesn't care what object id remote side
	 *            advertise. Use {@link org.eclipse.jgit.lib.ObjectId#zeroId()}
	 *            when expecting no remote ref with this name.
	 * @throws java.io.IOException
	 *             when I/O error occurred during creating
	 *             {@link org.eclipse.jgit.transport.TrackingRefUpdate} for
	 *             local tracking branch or srcRef can't be resolved to any
	 *             object.
	 * @throws java.lang.IllegalArgumentException
	 *             if some required parameter was null
	 */
	public RemoteRefUpdate(Repository localDb, Ref srcRef, string remoteName, bool forceUpdate, string localName, ObjectId expectedOldObjectId) : this(localDb, srcRef != null ? srcRef.GetName() : null, srcRef != null ? srcRef.GetObjectId() : null, remoteName, forceUpdate, localName, expectedOldObjectId) {
	}

	/*
	 * Construct remote ref update request by providing an update specification.
	 * Object is created with default
	 * {@link org.eclipse.jgit.transport.RemoteRefUpdate.Status#NOT_ATTEMPTED}
	 * status and no message.
	 *
	 * @param localDb
	 *            local repository to push from.
	 * @param srcRef
	 *            source revision to label srcId with. If null srcId.name() will
	 *            be used instead.
	 * @param srcId
	 *            The new object that the caller wants remote ref to be after
	 *            update. Use null or
	 *            {@link org.eclipse.jgit.lib.ObjectId#zeroId()} for delete
	 *            request.
	 * @param remoteName
	 *            full name of a remote ref to update, e.g. "refs/heads/master"
	 *            (no wildcard, no short name).
	 * @param forceUpdate
	 *            true when caller want remote ref to be updated regardless
	 *            whether it is fast-forward update (old object is ancestor of
	 *            new object).
	 * @param localName
	 *            optional full name of a local stored tracking branch, to
	 *            update after push, e.g. "refs/remotes/zawir/dirty" (no
	 *            wildcard, no short name); null if no local tracking branch
	 *            should be updated.
	 * @param expectedOldObjectId
	 *            optional object id that caller is expecting, requiring to be
	 *            advertised by remote side before update; update will take
	 *            place ONLY if remote side advertise exactly this expected id;
	 *            null if caller doesn't care what object id remote side
	 *            advertise. Use {@link org.eclipse.jgit.lib.ObjectId#zeroId()}
	 *            when expecting no remote ref with this name.
	 * @throws java.io.IOException
	 *             when I/O error occurred during creating
	 *             {@link org.eclipse.jgit.transport.TrackingRefUpdate} for
	 *             local tracking branch or srcRef can't be resolved to any
	 *             object.
	 * @throws java.lang.IllegalArgumentException
	 *             if some required parameter was null
	 */
	public RemoteRefUpdate(Repository localDb, string srcRef, ObjectId srcId, string remoteName, bool forceUpdate, string localName, ObjectId expectedOldObjectId) : this(localDb, srcRef, srcId, remoteName, forceUpdate, localName, null, expectedOldObjectId) {
	}

	private RemoteRefUpdate(Repository localDb, string srcRef, ObjectId srcId, string remoteName, bool forceUpdate, string localName, Collection<RefSpec> fetchSpecs, ObjectId expectedOldObjectId) {
		if (fetchSpecs == null) {
			if (remoteName == null) {
				throw new System.ArgumentException(JGitText.Get().remoteNameCannotBeNull);
			}
			if (srcId == null && srcRef != null) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().sourceRefDoesntResolveToAnyObject, srcRef));
			}
		}
		if (srcRef != null) {
			this.srcRef = srcRef;
		}
		else if (srcId != null && !srcId.Equals(ObjectId.ZeroId())) {
			this.srcRef = srcId.Name();
		}
		else {
			this.srcRef = null;
		}
		if (srcId != null) {
			this.newObjectId = srcId;
		}
		else {
			this.newObjectId = ObjectId.ZeroId();
		}
		this.fetchSpecs = fetchSpecs;
		this.remoteName = remoteName;
		this.forceUpdate = forceUpdate;
		if (localName != null && localDb != null) {
			localUpdate = localDb.UpdateRef(localName);
			localUpdate.SetForceUpdate(true);
			localUpdate.SetRefLogMessage("push", true);
			//$NON-NLS-1$
			localUpdate.SetNewObjectId(newObjectId);
			trackingRefUpdate = new TrackingRefUpdate(true, remoteName, localName, localUpdate.GetOldObjectId() != null ? localUpdate.GetOldObjectId() : ObjectId.ZeroId(), newObjectId);
		}
		else {
			trackingRefUpdate = null;
		}
		this.localDb = localDb;
		this.expectedOldObjectId = expectedOldObjectId;
		this.status = RemoteRefUpdate.Status.NOT_ATTEMPTED;
	}

	/*
	 * Create a new instance of this object basing on existing instance for
	 * configuration. State (like {@link #getMessage()}, {@link #getStatus()})
	 * of base object is not shared. Expected old object id is set up from
	 * scratch, as this constructor may be used for 2-stage push: first one
	 * being dry run, second one being actual push.
	 *
	 * @param base
	 *            configuration base.
	 * @param newExpectedOldObjectId
	 *            new expected object id value.
	 * @throws java.io.IOException
	 *             when I/O error occurred during creating
	 *             {@link org.eclipse.jgit.transport.TrackingRefUpdate} for
	 *             local tracking branch or srcRef of base object no longer can
	 *             be resolved to any object.
	 */
	public RemoteRefUpdate(RemoteRefUpdate @base, ObjectId newExpectedOldObjectId) : this(@base.localDb, @base.srcRef, @base.newObjectId, @base.remoteName, @base.forceUpdate, (@base.trackingRefUpdate == null ? null : @base.trackingRefUpdate.GetLocalName()), @base.fetchSpecs, newExpectedOldObjectId) {
	}

	/*
	 * Creates a "placeholder" update for the "matching" RefSpec ":".
	 *
	 * @param localDb
	 *            local repository to push from
	 * @param forceUpdate
	 *            whether non-fast-forward updates shall be allowed
	 * @param fetchSpecs
	 *            The fetch {@link RefSpec}s to use when this placeholder is
	 *            expanded to determine remote tracking branch updates
	 */
	internal RemoteRefUpdate(Repository localDb, bool forceUpdate, Collection<RefSpec> fetchSpecs) {
		this.localDb = localDb;
		this.forceUpdate = forceUpdate;
		this.fetchSpecs = fetchSpecs;
		this.trackingRefUpdate = null;
		this.srcRef = null;
		this.remoteName = null;
		this.newObjectId = null;
		this.status = RemoteRefUpdate.Status.NOT_ATTEMPTED;
	}

	/*
	 * Tells whether this {@link RemoteRefUpdate} is a placeholder for a
	 * "matching" {@link RefSpec}.
	 *
	 * @return {@code true} if this is a placeholder, {@code false} otherwise
	 * @since 6.1
	 */
	public virtual bool IsMatching() {
		return fetchSpecs != null;
	}

	/*
	 * Retrieves the fetch {@link RefSpec}s of this {@link RemoteRefUpdate}.
	 *
	 * @return the fetch {@link RefSpec}s, or {@code null} if
	 *         {@code this.}{@link #isMatching()} {@code == false}
	 */
	internal virtual Collection<RefSpec> GetFetchSpecs() {
		return fetchSpecs;
	}

	/*
	 * Get expected old object id
	 *
	 * @return expectedOldObjectId required to be advertised by remote side, as
	 *         set in constructor; may be null.
	 */
	public virtual ObjectId GetExpectedOldObjectId() {
		return expectedOldObjectId;
	}

	/*
	 * Whether some object is required to be advertised by remote side, as set
	 * in constructor
	 *
	 * @return true if some object is required to be advertised by remote side,
	 *         as set in constructor; false otherwise.
	 */
	public virtual bool IsExpectingOldObjectId() {
		return expectedOldObjectId != null;
	}

	/*
	 * Get new object id
	 *
	 * @return newObjectId for remote ref, as set in constructor.
	 */
	public virtual ObjectId GetNewObjectId() {
		return newObjectId;
	}

	/*
	 * Whether this update is a deleting update
	 *
	 * @return true if this update is deleting update; false otherwise.
	 */
	public virtual bool IsDelete() {
		return ObjectId.ZeroId().Equals(newObjectId);
	}

	/*
	 * Get name of remote ref to update
	 *
	 * @return name of remote ref to update, as set in constructor.
	 */
	public virtual string GetRemoteName() {
		return remoteName;
	}

	/*
	 * Get tracking branch update if localName was set in constructor.
	 *
	 * @return local tracking branch update if localName was set in constructor.
	 */
	public virtual TrackingRefUpdate GetTrackingRefUpdate() {
		return trackingRefUpdate;
	}

	/*
	 * Get source revision as specified by user (in constructor)
	 *
	 * @return source revision as specified by user (in constructor), could be
	 *         any string parseable by
	 *         {@link org.eclipse.jgit.lib.Repository#resolve(String)}; can be
	 *         null if specified that way in constructor - this stands for
	 *         delete request.
	 */
	public virtual string GetSrcRef() {
		return srcRef;
	}

	/*
	 * Whether user specified a local tracking branch for remote update
	 *
	 * @return true if user specified a local tracking branch for remote update;
	 *         false otherwise.
	 */
	public virtual bool HasTrackingRefUpdate() {
		return trackingRefUpdate != null;
	}

	/*
	 * Whether this update is forced regardless of old remote ref object
	 *
	 * @return true if this update is forced regardless of old remote ref
	 *         object; false otherwise.
	 */
	public virtual bool IsForceUpdate() {
		return forceUpdate;
	}

	/*
	 * Get status of remote ref update operation.
	 *
	 * @return status of remote ref update operation.
	 */
	public virtual RemoteRefUpdate.Status GetStatus() {
		return status;
	}

	/*
	 * Check whether update was fast-forward. Note that this result is
	 * meaningful only after successful update (when status is
	 * {@link org.eclipse.jgit.transport.RemoteRefUpdate.Status#OK}).
	 *
	 * @return true if update was fast-forward; false otherwise.
	 */
	public virtual bool IsFastForward() {
		return fastForward;
	}

	/*
	 * Get message describing reasons of status when needed/possible; may be
	 * null.
	 *
	 * @return message describing reasons of status when needed/possible; may be
	 *         null.
	 */
	public virtual string GetMessage() {
		return message;
	}

	internal virtual void SetExpectedOldObjectId(ObjectId id) {
		expectedOldObjectId = id;
	}

	internal virtual void SetStatus(RemoteRefUpdate.Status status) {
		this.status = status;
	}

	internal virtual void SetFastForward(bool fastForward) {
		this.fastForward = fastForward;
	}

	internal virtual void SetMessage(string message) {
		this.message = message;
	}

	/*
	 * Update locally stored tracking branch with the new object.
	 *
	 * @param walk
	 *            walker used for checking update properties.
	 * @throws java.io.IOException
	 *             when I/O error occurred during update
	 */
	protected internal virtual void UpdateTrackingRef(RevWalk walk) {
		if (IsDelete()) {
			trackingRefUpdate.SetResult(localUpdate.Delete(walk));
		}
		else {
			trackingRefUpdate.SetResult(localUpdate.Update(walk));
		}
	}

	public override string ToString() {
		return "RemoteRefUpdate[remoteName=" + remoteName + ", " + status + ", " + (expectedOldObjectId != null ? expectedOldObjectId.Name() : "(null)") + "..." + (newObjectId != null ? newObjectId.Name() : "(null)") + (fastForward ? ", fastForward" : "") + ", srcRef=" + srcRef + (forceUpdate ? ", forceUpdate" : "") + ", message=" + (message != null ? "\"" + message + "\"" : "null") + "]";
	}
}
