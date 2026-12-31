/*
 * Copyright (C) 2008-2012, Google Inc.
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
using ProposedTimestamp = NGit.Util.Time.ProposedTimestamp;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Batch of reference updates to be applied to a repository.</summary>
/// <remarks>
/// The batch update is primarily useful in the transport code, where a client or
/// server is making changes to more than one reference at a time.
/// </remarks>
public class BatchRefUpdate {
	/// <summary>
	/// Maximum delay the calling thread will tolerate while waiting for a
	/// <c>MonotonicClock</c> to resolve associated <see cref="ProposedTimestamp"/>s.
	/// </summary>
	/// <remarks>
	/// A default of 5 seconds was chosen by guessing. A common assumption is
	/// clock skew between machines on the same LAN using an NTP server also on
	/// the same LAN should be under 5 seconds. 5 seconds is also not that long
	/// for a large `git push` operation to complete.
	/// </remarks>
	[Sharpen.JavaName("MAX_WAIT")] protected internal static readonly Duration MaxWait = Duration.OfSeconds(5);

	private readonly global::NGit.RefDatabase refdb;

	/// <summary>Commands to apply during this batch.</summary>
	private readonly List<ReceiveCommand> commands;

	/// <summary>Does the caller permit a forced update on a reference?</summary>
	private bool allowNonFastForwards;

	/// <summary>Identity to record action as within the reflog.</summary>
	private PersonIdent refLogIdent;

	/// <summary>Message the caller wants included in the reflog.</summary>
	private string refLogMessage;

	/// <summary>Should the result value be appended to <c>refLogMessage</c>.</summary>
	private bool refLogIncludeResult;

	/// <summary>
	/// Should reflogs be written even if the configured default for this ref is
	/// not to write it.
	/// </summary>
	private bool forceRefLog;

	/// <summary>Push certificate associated with this update.</summary>
	private global::NGit.Transport.PushCertificate pushCert;

	/// <summary>Whether updates should be atomic.</summary>
	private bool atomic;

	/// <summary>Push options associated with this update.</summary>
	private List<string> pushOptions;

	/// <summary>Associated timestamps that should be blocked on before update.</summary>
	private List<ProposedTimestamp> timestamps;

	/// <summary>Initialize a new batch update.</summary>
	/// <param name="refdb">the reference database of the repository to be updated.</param>
	protected internal BatchRefUpdate(global::NGit.RefDatabase refdb) {
		this.refdb = refdb;
		this.commands = new ArrayList<ReceiveCommand>();
		this.atomic = refdb.PerformsAtomicTransactions();
	}

	/// <summary>
	/// Whether the batch update will permit a non-fast-forward update to an
	/// existing reference.
	/// </summary>
	/// <value>
	/// true if the batch update will permit a non-fast-forward update to
	///         an existing reference.
	/// </value>
	public virtual bool IsAllowNonFastForwards => allowNonFastForwards;

	/// <summary>Set if this update wants to permit a forced update.</summary>
	/// <param name="allow">true if this update batch should ignore merge tests.</param>
	/// <returns><c>this</c>.</returns>
	public virtual BatchRefUpdate SetAllowNonFastForwards(bool allow) {
		allowNonFastForwards = allow;
		return this;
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
	/// <returns><c>this</c>.</returns>
	/// <remarks>
	/// The timestamp portion of the identity is ignored. A new identity with the
	/// current timestamp will be created automatically when the update occurs
	/// and the log record is written.
	/// </remarks>
	public virtual BatchRefUpdate SetRefLogIdent(PersonIdent pi) {
		refLogIdent = pi;
		return this;
	}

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
	/// <returns>true if the message should include the result.</returns>
	/// <remarks>
	/// Describes the default for commands in this batch that do not override it
	/// with
	/// <see cref="ReceiveCommand.SetRefLogMessage"/>.
	/// </remarks>
	public virtual bool IsRefLogIncludingResult() {
		return refLogIncludeResult;
	}

	/// <summary>Set the message to include in the reflog.</summary>
	/// <param name="msg">
	/// the message to describe this change. If null and appendStatus
	///            is false, the reflog will not be updated.
	/// </param>
	/// <param name="appendStatus">
	/// true if the status of the ref change (fast-forward or
	///            forced-update) should be appended to the user supplied
	///            message.
	/// </param>
	/// <returns><c>this</c>.</returns>
	/// <remarks>
	/// <para>
	/// Repository implementations may limit which reflogs are written by
	/// default, based on the project configuration. If a repo is not configured
	/// to write logs for this ref by default, setting the message alone may have
	/// no effect. To indicate that the repo should write logs for this update in
	/// spite of configured defaults, use <see cref="BatchRefUpdate.SetForceRefLog"/>.
	/// </para><para>
	/// Describes the default for commands in this batch that do not override it
	/// with
	/// <see cref="ReceiveCommand.SetRefLogMessage"/>.</para>
	/// </remarks>
	public virtual BatchRefUpdate SetRefLogMessage(string msg, bool appendStatus) {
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
		return this;
	}

	/// <summary>Don't record this update in the ref's associated reflog.</summary>
	/// <returns><c>this</c>.</returns>
	/// <remarks>Equivalent to <c>setRefLogMessage(null, false)</c>.</remarks>
	public virtual BatchRefUpdate DisableRefLog() {
		refLogMessage = null;
		refLogIncludeResult = false;
		return this;
	}

	/// <summary>Force writing a reflog for the updated ref.</summary>
	/// <param name="force">whether to force.</param>
	/// <returns><c>this</c></returns>
	public virtual BatchRefUpdate SetForceRefLog(bool force) {
		forceRefLog = force;
		return this;
	}

	/// <summary>Check whether log has been disabled by <see cref="BatchRefUpdate.DisableRefLog"/>.</summary>
	/// <returns>true if disabled.</returns>
	public virtual bool IsRefLogDisabled() {
		return refLogMessage == null;
	}

	/// <summary>Check whether the reflog should be written regardless of repo defaults.</summary>
	/// <returns>whether force writing is enabled.</returns>
	protected internal virtual bool IsForceRefLog() {
		return forceRefLog;
	}

	/// <summary>Request that all updates in this batch be performed atomically.</summary>
	/// <param name="atomic">whether updates should be atomic.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// When atomic updates are used, either all commands apply successfully, or
	/// none do. Commands that might have otherwise succeeded are rejected with
	/// <c>REJECTED_OTHER_REASON</c>.
	/// </para><para>
	/// This method only works if the underlying ref database supports atomic
	/// transactions, i.e.
	/// <see cref="global::NGit.RefDatabase.PerformsAtomicTransactions"/>
	/// returns true. Calling this method with true if the underlying ref
	/// database does not support atomic transactions will cause all commands to
	/// fail with <c>REJECTED_OTHER_REASON</c>.</para>
	/// </remarks>
	public virtual BatchRefUpdate SetAtomic(bool atomic) {
		this.atomic = atomic;
		return this;
	}

	/// <summary>Whether updates should be atomic.</summary>
	/// <value>atomic whether updates should be atomic.</value>
	public virtual bool IsAtomic => atomic;

	/// <summary>Set a push certificate associated with this update.</summary>
	/// <param name="cert">push certificate, may be null.</param>
	/// <remarks>
	/// This usually includes commands to update the refs in this batch, but is not
	/// required to.
	/// </remarks>
	public virtual void SetPushCertificate(global::NGit.Transport.PushCertificate cert) {
		pushCert = cert;
	}

	/// <summary>Set the push certificate associated with this update.</summary>
	/// <value>push certificate, may be null.</value>
	/// <remarks>
	/// This usually includes commands to update the refs in this batch, but is not
	/// required to.
	/// </remarks>
	protected internal virtual global::NGit.Transport.PushCertificate PushCertificate => pushCert;

	/// <summary>Get commands this update will process.</summary>
	/// <value>commands this update will process.</value>
	public virtual List<ReceiveCommand> Commands => Collections.UnmodifiableList<ReceiveCommand>(commands);

	/// <summary>Add a single command to this batch update.</summary>
	/// <param name="cmd">the command to add, must not be null.</param>
	/// <returns><c>this</c>.</returns>
	public virtual BatchRefUpdate AddCommand(ReceiveCommand cmd) {
		commands.Add(cmd);
		return this;
	}

	/// <summary>Add commands to this batch update.</summary>
	/// <param name="cmd">the commands to add, must not be null.</param>
	/// <returns><c>this</c>.</returns>
	public virtual BatchRefUpdate AddCommand(params ReceiveCommand[] cmd) {
		return AddCommand(Arrays.AsList<ReceiveCommand>(cmd));
	}

	/// <summary>Add commands to this batch update.</summary>
	/// <param name="cmd">the commands to add, must not be null.</param>
	/// <returns><c>this</c>.</returns>
	public virtual BatchRefUpdate AddCommand(Collection<ReceiveCommand> cmd) {
		commands.AddAll(cmd);
		return this;
	}

	/// <summary>Gets the list of option strings associated with this update.</summary>
	/// <value>
	/// push options that were passed to <see cref="BatchRefUpdate.Execute"/>; prior to calling
	///         <see cref="BatchRefUpdate.Execute"/>, always returns null.
	/// </value>
	public virtual List<string> PushOptions => pushOptions;

	/// <summary>Set push options associated with this update.</summary>
	/// <param name="options">options passed to <c>execute</c>.</param>
	/// <remarks>
	/// Implementations must call this at the top of <c>execute(RevWalk,
	/// ProgressMonitor, List)</c>.
	/// </remarks>
	protected internal virtual void SetPushOptions(List<string> options) {
		pushOptions = options;
	}

	/// <summary>Get list of timestamps the batch must wait for.</summary>
	/// <value>list of timestamps the batch must wait for.</value>
	public virtual List<ProposedTimestamp> ProposedTimestamps {
		get {
			if (timestamps != null) {
				return Collections.UnmodifiableList<ProposedTimestamp>(timestamps);
			}
			return Collections.EmptyList<ProposedTimestamp>();
		}
	}

	/// <summary>Request the batch to wait for the affected timestamps to resolve.</summary>
	/// <param name="ts">a <see cref="ProposedTimestamp"/> object.</param>
	/// <returns><c>this</c>.</returns>
	public virtual BatchRefUpdate AddProposedTimestamp(ProposedTimestamp ts) {
		if (timestamps == null) {
			timestamps = new ArrayList<ProposedTimestamp>(4);
		}
		timestamps.Add(ts);
		return this;
	}

	/// <summary>Execute this batch update.</summary>
	/// <param name="walk">
	/// a RevWalk to parse tags in case the storage system wants to
	///            store them pre-peeled, a common performance optimization.
	/// </param>
	/// <param name="monitor">progress monitor to receive update status on.</param>
	/// <param name="options">a list of option strings; set null to execute without</param>
	/// <exception cref="System.IO.IOException">
	/// the database is unable to accept the update. Individual
	///             command status must be tested to determine if there is a
	///             partial failure, or a total failure.
	/// </exception>
	/// <remarks>
	/// <para>
	/// The default implementation of this method performs a sequential reference
	/// update over each reference.
	/// </para><para>
	/// Implementations must respect the atomicity requirements of the underlying
	/// database as described in <see cref="BatchRefUpdate.SetAtomic"/> and
	/// <see cref="global::NGit.RefDatabase.PerformsAtomicTransactions"/>.</para>
	/// </remarks>
	public virtual void Execute(RevWalk walk, IProgressMonitor monitor, List<string> options) {
		if (atomic && !refdb.PerformsAtomicTransactions()) {
			foreach (ReceiveCommand c in commands) {
				if (c.GetResult() == ReceiveCommand.Result.NotAttempted) {
					c.SetResult(ReceiveCommand.Result.RejectedOtherReason, JGitText.Get().atomicRefUpdatesNotSupported);
				}
			}
			return;
		}
		if (!BlockUntilTimestamps(MaxWait)) {
			return;
		}
		if (options != null) {
			SetPushOptions(options);
		}
		monitor.BeginTask(JGitText.Get().updatingReferences, commands.Size());
		List<ReceiveCommand> commands2 = new ArrayList<ReceiveCommand>(commands.Size());
		// First delete refs. This may free the name space for some of the
		// updates.
		foreach (ReceiveCommand cmd in commands) {
			try {
				if (cmd.GetResult() == ReceiveCommand.Result.NotAttempted) {
					if (IsMissing(walk, cmd.OldId) || IsMissing(walk, cmd.NewId)) {
						cmd.SetResult(ReceiveCommand.Result.RejectedMissingObject);
						continue;
					}
					cmd.UpdateType(walk);
					switch (cmd.GetType().Ordinal()) {
					case 0 /* CREATE */:
						commands2.Add(cmd);
						break;
					case 1 /* UPDATE */:
					case 2 /* UPDATE_NONFASTFORWARD */:
						commands2.Add(cmd);
						break;
					case 3 /* DELETE */:
						RefUpdate rud = NewUpdate(cmd);
						monitor.Update(1);
						cmd.SetResult(rud.Delete(walk));
						break;
					}
				}
			}
			catch (System.IO.IOException err) {
				cmd.SetResult(ReceiveCommand.Result.RejectedOtherReason, MessageFormat.Format(JGitText.Get().lockError, err.Message));
			}
		}
		if (!commands2.IsEmpty()) {
			// Perform updates that may require more room in the name space
			foreach (ReceiveCommand cmd in commands2) {
				try {
					if (cmd.GetResult() == ReceiveCommand.Result.NotAttempted) {
						cmd.UpdateType(walk);
						switch (cmd.GetType().Ordinal()) {
						case 3 /* DELETE */:
							// Performed in the first phase
							break;
						case 1 /* UPDATE */:
						case 2 /* UPDATE_NONFASTFORWARD */:
						case 0 /* CREATE */:
							RefUpdate ru = NewUpdate(cmd);
							cmd.SetResult(ru.Update(walk));
							break;
						}
					}
				}
				catch (System.IO.IOException err) {
					cmd.SetResult(ReceiveCommand.Result.RejectedOtherReason, MessageFormat.Format(JGitText.Get().lockError, err.Message));
				}
				finally {
					monitor.Update(1);
				}
			}
		}
		monitor.EndTask();
	}

	/// <summary>Get the ref database associated with this update.</summary>
	/// <value>the ref database.</value>
	public virtual global::NGit.RefDatabase RefDatabase => refdb;

	private static bool IsMissing(RevWalk walk, ObjectId id) {
		if (id.Equals(ObjectId.ZeroId())) {
			return false;
			// Explicit add or delete is not missing.
		}
		try {
			walk.ParseAny(id);
			return false;
		}
		catch (MissingObjectException e) {
			return true;
		}
	}

	/// <summary>Wait for timestamps to be in the past, aborting commands on timeout.</summary>
	/// <param name="maxWait">maximum amount of time to wait for timestamps to resolve.</param>
	/// <returns>
	/// true if timestamps were successfully waited for; false if
	///         commands were aborted.
	/// </returns>
	protected internal virtual bool BlockUntilTimestamps(Duration maxWait) {
		if (timestamps == null) {
			return true;
		}
		try {
			ProposedTimestamp.BlockUntil(timestamps, maxWait);
			return true;
		}
		catch (TimeoutException e) {
			string msg = JGitText.Get().timeIsUncertain;
			foreach (ReceiveCommand c in commands) {
				if (c.GetResult() == ReceiveCommand.Result.NotAttempted) {
					c.SetResult(ReceiveCommand.Result.RejectedOtherReason, msg);
				}
			}
			return false;
		}
		catch (System.Threading.ThreadInterruptedException e) {
			string msg = JGitText.Get().timeIsUncertain;
			foreach (ReceiveCommand c in commands) {
				if (c.GetResult() == ReceiveCommand.Result.NotAttempted) {
					c.SetResult(ReceiveCommand.Result.RejectedOtherReason, msg);
				}
			}
			return false;
		}
	}

	/// <summary>Execute this batch update without option strings.</summary>
	/// <param name="walk">
	/// a RevWalk to parse tags in case the storage system wants to
	///            store them pre-peeled, a common performance optimization.
	/// </param>
	/// <param name="monitor">progress monitor to receive update status on.</param>
	/// <exception cref="System.IO.IOException">
	/// the database is unable to accept the update. Individual
	///             command status must be tested to determine if there is a
	///             partial failure, or a total failure.
	/// </exception>
	public virtual void Execute(RevWalk walk, IProgressMonitor monitor) {
		Execute(walk, monitor, null);
	}

	/// <summary>Get all path prefixes of a ref name.</summary>
	/// <param name="name">ref name.</param>
	/// <returns>
	/// path prefixes of the ref name. For <c>refs/heads/foo</c>, returns
	///         <c>refs</c> and <c>refs/heads</c>.
	/// </returns>
	protected internal static Collection<string> GetPrefixes(string name) {
		Collection<string> ret = new HashSet<string>();
		AddPrefixesTo(name, ret);
		return ret;
	}

	/// <summary>Add prefixes of a ref name to an existing collection.</summary>
	/// <param name="name">ref name.</param>
	/// <param name="out">
	/// path prefixes of the ref name. For <c>refs/heads/foo</c>,
	///            returns <c>refs</c> and <c>refs/heads</c>.
	/// </param>
	protected internal static void AddPrefixesTo(string name, Collection<string> @out) {
		int p1 = name.IndexOfOrdinal('/');
		while (p1 > 0) {
			@out.Add(name.SubstringTo(0, p1));
			p1 = name.IndexOfOrdinal('/', p1 + 1);
		}
	}

	/// <summary>Create a new RefUpdate copying the batch settings.</summary>
	/// <param name="cmd">specific command the update should be created to copy.</param>
	/// <returns>a single reference update command.</returns>
	/// <exception cref="System.IO.IOException">
	/// the reference database cannot make a new update object for
	///             the given reference.
	/// </exception>
	protected internal virtual RefUpdate NewUpdate(ReceiveCommand cmd) {
		RefUpdate ru = refdb.NewUpdate(cmd.RefName, false);
		if (IsRefLogDisabled(cmd)) {
			ru.DisableRefLog();
		}
		else {
			ru.SetRefLogIdent(refLogIdent);
			ru.SetRefLogMessage(GetRefLogMessage(cmd), IsRefLogIncludingResult(cmd));
			ru.SetForceRefLog(IsForceRefLog(cmd));
		}
		ru.SetPushCertificate(pushCert);
		switch (cmd.GetType().Ordinal()) {
		case 3 /* DELETE */:
			if (!ObjectId.ZeroId().Equals(cmd.OldId)) {
				ru.SetExpectedOldObjectId(cmd.OldId);
			}
			ru.IsForceUpdate = true;
			return ru;
		case 0 /* CREATE */:
		case 1 /* UPDATE */:
		case 2 /* UPDATE_NONFASTFORWARD */:
		default:
			ru.IsForceUpdate = IsAllowNonFastForwards;
			ru.SetExpectedOldObjectId(cmd.OldId);
			ru.SetNewObjectId(cmd.NewId);
			return ru;
		}
	}

	/// <summary>Check whether reflog is disabled for a command.</summary>
	/// <param name="cmd">specific command.</param>
	/// <returns>
	/// whether the reflog is disabled, taking into account the state from
	///         this instance as well as overrides in the given command.
	/// </returns>
	protected internal virtual bool IsRefLogDisabled(ReceiveCommand cmd) {
		return cmd.HasCustomRefLog() ? cmd.IsRefLogDisabled : IsRefLogDisabled();
	}

	/// <summary>Get reflog message for a command.</summary>
	/// <param name="cmd">specific command.</param>
	/// <returns>
	/// reflog message, taking into account the state from this instance as
	///         well as overrides in the given command.
	/// </returns>
	protected internal virtual string GetRefLogMessage(ReceiveCommand cmd) {
		return cmd.HasCustomRefLog() ? cmd.RefLogMessage : RefLogMessage;
	}

	/// <summary>Check whether the reflog message for a command should include the result.</summary>
	/// <param name="cmd">specific command.</param>
	/// <returns>
	/// whether the reflog message should show the result, taking into
	///         account the state from this instance as well as overrides in the
	///         given command.
	/// </returns>
	protected internal virtual bool IsRefLogIncludingResult(ReceiveCommand cmd) {
		return cmd.HasCustomRefLog() ? cmd.IsRefLogIncludingResult : IsRefLogIncludingResult();
	}

	/// <summary>
	/// Check whether the reflog for a command should be written regardless of repo
	/// defaults.
	/// </summary>
	/// <param name="cmd">specific command.</param>
	/// <returns>whether force writing is enabled.</returns>
	protected internal virtual bool IsForceRefLog(ReceiveCommand cmd) {
		bool? isForceRefLog = cmd.IsForceRefLog;
		return isForceRefLog != null ? isForceRefLog.BooleanValue() : IsForceRefLog();
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append(this.GetType().GetSimpleName()).Append('[');
		if (commands.IsEmpty()) {
			return r.Append(']').ToString();
		}
		r.Append('\n');
		foreach (ReceiveCommand cmd in commands) {
			r.Append("  ");
			//$NON-NLS-1$
			r.Append(cmd);
			r.Append("  (").Append(cmd.GetResult());
			//$NON-NLS-1$
			if (cmd.Message != null) {
				r.Append(": ").Append(cmd.Message);
				//$NON-NLS-1$
			}
			r.Append(")\n");
			//$NON-NLS-1$
		}
		return r.Append(']').ToString();
	}
}
