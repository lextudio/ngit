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
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Represent request and status of a remote ref update. Specification is
/// provided by client, while status is handled by
/// <see cref="PushProcess"/> class, being read-only for
/// client.
/// </summary>
/// <remarks>
/// Client can create instances of this class directly, basing on user
/// specification and advertised refs
/// (<see cref="IConnection"/> or through
/// <see cref="Transport"/> helper methods. Apply this
/// specification on remote repository using
/// <see cref="Transport.Push"/>
/// method.
/// </remarks>
public class RemoteRefUpdate {
	/// <summary>Represent current status of a remote ref update.</summary>
	public class Status : Sharpen.Enum {
		/// <summary>
		/// Push process hasn't yet attempted to update this ref. This is the
		/// default status, prior to push process execution.
		/// </summary>
		[Sharpen.JavaName("NOT_ATTEMPTED")] public static readonly Status NotAttempted = (Status)new Status().Init("NOT_ATTEMPTED", 0);

		/// <summary>Remote ref was up to date, there was no need to update anything.</summary>
		[Sharpen.JavaName("UP_TO_DATE")] public static readonly Status UpToDate = (Status)new Status().Init("UP_TO_DATE", 1);

		/// <summary>
		/// Remote ref update was rejected, as it would cause non fast-forward
		/// update.
		/// </summary>
		[Sharpen.JavaName("REJECTED_NONFASTFORWARD")] public static readonly Status RejectedNonfastforward = (Status)new Status().Init("REJECTED_NONFASTFORWARD", 2);

		/// <summary>
		/// Remote ref update was rejected, because remote side doesn't
		/// support/allow deleting refs.
		/// </summary>
		[Sharpen.JavaName("REJECTED_NODELETE")] public static readonly Status RejectedNodelete = (Status)new Status().Init("REJECTED_NODELETE", 3);

		/// <summary>
		/// Remote ref update was rejected, because old object id on remote
		/// repository wasn't the same as defined expected old object.
		/// </summary>
		[Sharpen.JavaName("REJECTED_REMOTE_CHANGED")] public static readonly Status RejectedRemoteChanged = (Status)new Status().Init("REJECTED_REMOTE_CHANGED", 4);

		/// <summary>
		/// Remote ref update was rejected for other reason, possibly described
		/// in <see cref="RemoteRefUpdate.Message"/>.
		/// </summary>
		[Sharpen.JavaName("REJECTED_OTHER_REASON")] public static readonly Status RejectedOtherReason = (Status)new Status().Init("REJECTED_OTHER_REASON", 5);

		/// <summary>
		/// Remote ref didn't exist. Can occur on delete request of a non
		/// existing ref.
		/// </summary>
		[Sharpen.JavaName("NON_EXISTING")] public static readonly Status NonExisting = (Status)new Status().Init("NON_EXISTING", 6);

		/// <summary>
		/// Push process is awaiting update report from remote repository. This
		/// is a temporary state or state after critical error in push process.
		/// </summary>
		[Sharpen.JavaName("AWAITING_REPORT")] public static readonly Status AwaitingReport = (Status)new Status().Init("AWAITING_REPORT", 7);

		/// <summary>Remote ref was successfully updated.</summary>
		[Sharpen.JavaName("OK")] public static readonly Status Ok = (Status)new Status().Init("OK", 8);

		private static readonly Status[] values_ = { NotAttempted, UpToDate, RejectedNonfastforward, RejectedNodelete, RejectedRemoteChanged, RejectedOtherReason, NonExisting, AwaitingReport, Ok };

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

	private readonly global::NGit.Transport.TrackingRefUpdate trackingRefUpdate;

	private readonly string srcRef;

	private readonly bool forceUpdate;

	private RemoteRefUpdate.Status status;

	private bool fastForward;

	private string message;

	private readonly Repository localDb;

	private RefUpdate localUpdate;

	/// <summary>
	/// If set, the RemoteRefUpdate is a placeholder for the "matching" RefSpec
	/// to be expanded after the advertisements have been received in a push.
	/// </summary>
	private Collection<RefSpec> fetchSpecs;

	/// <summary>
	/// Construct remote ref update request by providing an update specification.
	/// Object is created with default
	/// <see cref="RemoteRefUpdate.Status.NotAttempted"/>
	/// status and no message.
	/// </summary>
	/// <param name="localDb">local repository to push from.</param>
	/// <param name="srcRef">
	/// source revision - any string resolvable by
	///            <see cref="Repository.Resolve"/>. This
	///            resolves to the new object that the caller want remote ref to
	///            be after update. Use null or
	///            <see cref="ObjectId.ZeroId"/> string for
	///            delete request.
	/// </param>
	/// <param name="remoteName">
	/// full name of a remote ref to update, e.g. "refs/heads/master"
	///            (no wildcard, no short name).
	/// </param>
	/// <param name="forceUpdate">
	/// true when caller want remote ref to be updated regardless
	///            whether it is fast-forward update (old object is ancestor of
	///            new object).
	/// </param>
	/// <param name="localName">
	/// optional full name of a local stored tracking branch, to
	///            update after push, e.g. "refs/remotes/zawir/dirty" (no
	///            wildcard, no short name); null if no local tracking branch
	///            should be updated.
	/// </param>
	/// <param name="expectedOldObjectId">
	/// optional object id that caller is expecting, requiring to be
	///            advertised by remote side before update; update will take
	///            place ONLY if remote side advertise exactly this expected id;
	///            null if caller doesn't care what object id remote side
	///            advertise. Use <see cref="ObjectId.ZeroId"/>
	///            when expecting no remote ref with this name.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// when I/O error occurred during creating
	///             <see cref="global::NGit.Transport.TrackingRefUpdate"/> for
	///             local tracking branch or srcRef can't be resolved to any
	///             object.
	/// </exception>
	/// <exception cref="System.ArgumentException">if some required parameter was null</exception>
	public RemoteRefUpdate(Repository localDb, string srcRef, string remoteName, bool forceUpdate, string localName, ObjectId expectedOldObjectId) : this(localDb, srcRef, srcRef != null ? localDb.Resolve(srcRef) : ObjectId.ZeroId(), remoteName, forceUpdate, localName, expectedOldObjectId) {
	}

	/// <summary>
	/// Construct remote ref update request by providing an update specification.
	/// Object is created with default
	/// <see cref="RemoteRefUpdate.Status.NotAttempted"/>
	/// status and no message.
	/// </summary>
	/// <param name="localDb">local repository to push from.</param>
	/// <param name="srcRef">source revision. Use null to delete.</param>
	/// <param name="remoteName">
	/// full name of a remote ref to update, e.g. "refs/heads/master"
	///            (no wildcard, no short name).
	/// </param>
	/// <param name="forceUpdate">
	/// true when caller want remote ref to be updated regardless
	///            whether it is fast-forward update (old object is ancestor of
	///            new object).
	/// </param>
	/// <param name="localName">
	/// optional full name of a local stored tracking branch, to
	///            update after push, e.g. "refs/remotes/zawir/dirty" (no
	///            wildcard, no short name); null if no local tracking branch
	///            should be updated.
	/// </param>
	/// <param name="expectedOldObjectId">
	/// optional object id that caller is expecting, requiring to be
	///            advertised by remote side before update; update will take
	///            place ONLY if remote side advertise exactly this expected id;
	///            null if caller doesn't care what object id remote side
	///            advertise. Use <see cref="ObjectId.ZeroId"/>
	///            when expecting no remote ref with this name.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// when I/O error occurred during creating
	///             <see cref="global::NGit.Transport.TrackingRefUpdate"/> for
	///             local tracking branch or srcRef can't be resolved to any
	///             object.
	/// </exception>
	/// <exception cref="System.ArgumentException">if some required parameter was null</exception>
	public RemoteRefUpdate(Repository localDb, IRef srcRef, string remoteName, bool forceUpdate, string localName, ObjectId expectedOldObjectId) : this(localDb, srcRef != null ? srcRef.Name : null, srcRef != null ? srcRef.ObjectId : null, remoteName, forceUpdate, localName, expectedOldObjectId) {
	}

	/// <summary>
	/// Construct remote ref update request by providing an update specification.
	/// Object is created with default
	/// <see cref="RemoteRefUpdate.Status.NotAttempted"/>
	/// status and no message.
	/// </summary>
	/// <param name="localDb">local repository to push from.</param>
	/// <param name="srcRef">
	/// source revision to label srcId with. If null srcId.name() will
	///            be used instead.
	/// </param>
	/// <param name="srcId">
	/// The new object that the caller wants remote ref to be after
	///            update. Use null or
	///            <see cref="ObjectId.ZeroId"/> for delete
	///            request.
	/// </param>
	/// <param name="remoteName">
	/// full name of a remote ref to update, e.g. "refs/heads/master"
	///            (no wildcard, no short name).
	/// </param>
	/// <param name="forceUpdate">
	/// true when caller want remote ref to be updated regardless
	///            whether it is fast-forward update (old object is ancestor of
	///            new object).
	/// </param>
	/// <param name="localName">
	/// optional full name of a local stored tracking branch, to
	///            update after push, e.g. "refs/remotes/zawir/dirty" (no
	///            wildcard, no short name); null if no local tracking branch
	///            should be updated.
	/// </param>
	/// <param name="expectedOldObjectId">
	/// optional object id that caller is expecting, requiring to be
	///            advertised by remote side before update; update will take
	///            place ONLY if remote side advertise exactly this expected id;
	///            null if caller doesn't care what object id remote side
	///            advertise. Use <see cref="ObjectId.ZeroId"/>
	///            when expecting no remote ref with this name.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// when I/O error occurred during creating
	///             <see cref="global::NGit.Transport.TrackingRefUpdate"/> for
	///             local tracking branch or srcRef can't be resolved to any
	///             object.
	/// </exception>
	/// <exception cref="System.ArgumentException">if some required parameter was null</exception>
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
			localUpdate.IsForceUpdate = true;
			localUpdate.SetRefLogMessage("push", true);
			//$NON-NLS-1$
			localUpdate.SetNewObjectId(newObjectId);
			trackingRefUpdate = new global::NGit.Transport.TrackingRefUpdate(true, remoteName, localName, localUpdate.OldObjectId != null ? localUpdate.OldObjectId : ObjectId.ZeroId(), newObjectId);
		}
		else {
			trackingRefUpdate = null;
		}
		this.localDb = localDb;
		this.expectedOldObjectId = expectedOldObjectId;
		this.status = RemoteRefUpdate.Status.NotAttempted;
	}

	/// <summary>
	/// Create a new instance of this object basing on existing instance for
	/// configuration. State (like <see cref="RemoteRefUpdate.Message"/>, <see cref="RemoteRefUpdate.GetStatus"/>)
	/// of base object is not shared. Expected old object id is set up from
	/// scratch, as this constructor may be used for 2-stage push: first one
	/// being dry run, second one being actual push.
	/// </summary>
	/// <param name="base">configuration base.</param>
	/// <param name="newExpectedOldObjectId">new expected object id value.</param>
	/// <exception cref="System.IO.IOException">
	/// when I/O error occurred during creating
	///             <see cref="global::NGit.Transport.TrackingRefUpdate"/> for
	///             local tracking branch or srcRef of base object no longer can
	///             be resolved to any object.
	/// </exception>
	public RemoteRefUpdate(RemoteRefUpdate @base, ObjectId newExpectedOldObjectId) : this(@base.localDb, @base.srcRef, @base.newObjectId, @base.remoteName, @base.forceUpdate, (@base.trackingRefUpdate == null ? null : @base.trackingRefUpdate.LocalName), @base.fetchSpecs, newExpectedOldObjectId) {
	}

	/// <summary>Creates a "placeholder" update for the "matching" RefSpec ":".</summary>
	/// <param name="localDb">local repository to push from</param>
	/// <param name="forceUpdate">whether non-fast-forward updates shall be allowed</param>
	/// <param name="fetchSpecs">
	/// The fetch <see cref="RefSpec"/>s to use when this placeholder is
	///            expanded to determine remote tracking branch updates
	/// </param>
	internal RemoteRefUpdate(Repository localDb, bool forceUpdate, Collection<RefSpec> fetchSpecs) {
		this.localDb = localDb;
		this.forceUpdate = forceUpdate;
		this.fetchSpecs = fetchSpecs;
		this.trackingRefUpdate = null;
		this.srcRef = null;
		this.remoteName = null;
		this.newObjectId = null;
		this.status = RemoteRefUpdate.Status.NotAttempted;
	}

	/// <summary>
	/// Tells whether this <see cref="RemoteRefUpdate"/> is a placeholder for a
	/// "matching" <see cref="RefSpec"/>.
	/// </summary>
	/// <value><c>true</c> if this is a placeholder, <c>false</c> otherwise</value>
	public virtual bool IsMatching => fetchSpecs != null;

	/// <summary>Retrieves the fetch <see cref="RefSpec"/>s of this <see cref="RemoteRefUpdate"/>.</summary>
	/// <value>
	/// the fetch <see cref="RefSpec"/>s, or <c>null</c> if
	///         <c>this.</c><see cref="RemoteRefUpdate.IsMatching"/> <c>== false</c>
	/// </value>
	internal virtual Collection<RefSpec> FetchSpecs => fetchSpecs;

	/// <summary>Get expected old object id</summary>
	/// <value>
	/// expectedOldObjectId required to be advertised by remote side, as
	///         set in constructor; may be null.
	/// </value>
	public virtual ObjectId ExpectedOldObjectId => expectedOldObjectId;

	/// <summary>
	/// Whether some object is required to be advertised by remote side, as set
	/// in constructor
	/// </summary>
	/// <value>
	/// true if some object is required to be advertised by remote side,
	///         as set in constructor; false otherwise.
	/// </value>
	public virtual bool IsExpectingOldObjectId => expectedOldObjectId != null;

	/// <summary>Get new object id</summary>
	/// <value>newObjectId for remote ref, as set in constructor.</value>
	public virtual ObjectId NewObjectId => newObjectId;

	/// <summary>Whether this update is a deleting update</summary>
	/// <value>true if this update is deleting update; false otherwise.</value>
	public virtual bool IsDelete => ObjectId.ZeroId().Equals(newObjectId);

	/// <summary>Get name of remote ref to update</summary>
	/// <value>name of remote ref to update, as set in constructor.</value>
	public virtual string RemoteName => remoteName;

	/// <summary>Get tracking branch update if localName was set in constructor.</summary>
	/// <value>local tracking branch update if localName was set in constructor.</value>
	public virtual global::NGit.Transport.TrackingRefUpdate TrackingRefUpdate => trackingRefUpdate;

	/// <summary>Get source revision as specified by user (in constructor)</summary>
	/// <value>
	/// source revision as specified by user (in constructor), could be
	///         any string parseable by
	///         <see cref="Repository.Resolve"/>; can be
	///         null if specified that way in constructor - this stands for
	///         delete request.
	/// </value>
	public virtual string SrcRef => srcRef;

	/// <summary>Whether user specified a local tracking branch for remote update</summary>
	/// <returns>
	/// true if user specified a local tracking branch for remote update;
	///         false otherwise.
	/// </returns>
	public virtual bool HasTrackingRefUpdate() {
		return trackingRefUpdate != null;
	}

	/// <summary>Whether this update is forced regardless of old remote ref object</summary>
	/// <value>
	/// true if this update is forced regardless of old remote ref
	///         object; false otherwise.
	/// </value>
	public virtual bool IsForceUpdate => forceUpdate;

	/// <summary>Get status of remote ref update operation.</summary>
	/// <returns>status of remote ref update operation.</returns>
	public virtual RemoteRefUpdate.Status GetStatus() {
		return status;
	}

	/// <summary>
	/// Check whether update was fast-forward. Note that this result is
	/// meaningful only after successful update (when status is
	/// <see cref="RemoteRefUpdate.Status.Ok"/>).
	/// </summary>
	/// <value>true if update was fast-forward; false otherwise.</value>
	public virtual bool IsFastForward => fastForward;

	/// <summary>
	/// Get message describing reasons of status when needed/possible; may be
	/// null.
	/// </summary>
	/// <value>
	/// message describing reasons of status when needed/possible; may be
	///         null.
	/// </value>
	public virtual string Message => message;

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

	/// <summary>Update locally stored tracking branch with the new object.</summary>
	/// <param name="walk">walker used for checking update properties.</param>
	/// <exception cref="System.IO.IOException">when I/O error occurred during update</exception>
	protected internal virtual void UpdateTrackingRef(RevWalk walk) {
		if (IsDelete) {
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
