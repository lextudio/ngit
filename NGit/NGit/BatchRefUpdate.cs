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
using PushCertificate = NGit.Transport.PushCertificate;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Batch of reference updates to be applied to a repository.
 * <p>
 * The batch update is primarily useful in the transport code, where a client or
 * server is making changes to more than one reference at a time.
 */
public class BatchRefUpdate {
	/*
	 * Maximum delay the calling thread will tolerate while waiting for a
	 * {@code MonotonicClock} to resolve associated {@link ProposedTimestamp}s.
	 * <p>
	 * A default of 5 seconds was chosen by guessing. A common assumption is
	 * clock skew between machines on the same LAN using an NTP server also on
	 * the same LAN should be under 5 seconds. 5 seconds is also not that long
	 * for a large `git push` operation to complete.
	 *
	 * @since 4.9
	 */
	protected internal static readonly Duration MAX_WAIT = Duration.OfSeconds(5);

	private readonly RefDatabase refdb;

	/* Commands to apply during this batch. */
	private readonly List<ReceiveCommand> commands;

	/* Does the caller permit a forced update on a reference? */
	private bool allowNonFastForwards;

	/* Identity to record action as within the reflog. */
	private PersonIdent refLogIdent;

	/* Message the caller wants included in the reflog. */
	private string refLogMessage;

	/* Should the result value be appended to {@link #refLogMessage}. */
	private bool refLogIncludeResult;

	/*
	 * Should reflogs be written even if the configured default for this ref is
	 * not to write it.
	 */
	private bool forceRefLog;

	/* Push certificate associated with this update. */
	private PushCertificate pushCert;

	/* Whether updates should be atomic. */
	private bool atomic;

	/* Push options associated with this update. */
	private List<string> pushOptions;

	/* Associated timestamps that should be blocked on before update. */
	private List<ProposedTimestamp> timestamps;

	/*
	 * Initialize a new batch update.
	 *
	 * @param refdb
	 *            the reference database of the repository to be updated.
	 */
	protected internal BatchRefUpdate(RefDatabase refdb) {
		this.refdb = refdb;
		this.commands = new ArrayList<ReceiveCommand>();
		this.atomic = refdb.PerformsAtomicTransactions();
	}

	/*
	 * Whether the batch update will permit a non-fast-forward update to an
	 * existing reference.
	 *
	 * @return true if the batch update will permit a non-fast-forward update to
	 *         an existing reference.
	 */
	public virtual bool IsAllowNonFastForwards() {
		return allowNonFastForwards;
	}

	/*
	 * Set if this update wants to permit a forced update.
	 *
	 * @param allow
	 *            true if this update batch should ignore merge tests.
	 * @return {@code this}.
	 */
	public virtual BatchRefUpdate SetAllowNonFastForwards(bool allow) {
		allowNonFastForwards = allow;
		return this;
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
	 * @return {@code this}.
	 */
	public virtual BatchRefUpdate SetRefLogIdent(PersonIdent pi) {
		refLogIdent = pi;
		return this;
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
	 * Check whether the reflog message should include the result of the update,
	 * such as fast-forward or force-update.
	 * <p>
	 * Describes the default for commands in this batch that do not override it
	 * with
	 * {@link org.eclipse.jgit.transport.ReceiveCommand#setRefLogMessage(String, boolean)}.
	 *
	 * @return true if the message should include the result.
	 */
	public virtual bool IsRefLogIncludingResult() {
		return refLogIncludeResult;
	}

	/*
	 * Set the message to include in the reflog.
	 * <p>
	 * Repository implementations may limit which reflogs are written by
	 * default, based on the project configuration. If a repo is not configured
	 * to write logs for this ref by default, setting the message alone may have
	 * no effect. To indicate that the repo should write logs for this update in
	 * spite of configured defaults, use {@link #setForceRefLog(boolean)}.
	 * <p>
	 * Describes the default for commands in this batch that do not override it
	 * with
	 * {@link org.eclipse.jgit.transport.ReceiveCommand#setRefLogMessage(String, boolean)}.
	 *
	 * @param msg
	 *            the message to describe this change. If null and appendStatus
	 *            is false, the reflog will not be updated.
	 * @param appendStatus
	 *            true if the status of the ref change (fast-forward or
	 *            forced-update) should be appended to the user supplied
	 *            message.
	 * @return {@code this}.
	 */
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

	/*
	 * Don't record this update in the ref's associated reflog.
	 * <p>
	 * Equivalent to {@code setRefLogMessage(null, false)}.
	 *
	 * @return {@code this}.
	 */
	public virtual BatchRefUpdate DisableRefLog() {
		refLogMessage = null;
		refLogIncludeResult = false;
		return this;
	}

	/*
	 * Force writing a reflog for the updated ref.
	 *
	 * @param force whether to force.
	 * @return {@code this}
	 * @since 4.9
	 */
	public virtual BatchRefUpdate SetForceRefLog(bool force) {
		forceRefLog = force;
		return this;
	}

	/*
	 * Check whether log has been disabled by {@link #disableRefLog()}.
	 *
	 * @return true if disabled.
	 */
	public virtual bool IsRefLogDisabled() {
		return refLogMessage == null;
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
	 * Request that all updates in this batch be performed atomically.
	 * <p>
	 * When atomic updates are used, either all commands apply successfully, or
	 * none do. Commands that might have otherwise succeeded are rejected with
	 * {@code REJECTED_OTHER_REASON}.
	 * <p>
	 * This method only works if the underlying ref database supports atomic
	 * transactions, i.e.
	 * {@link org.eclipse.jgit.lib.RefDatabase#performsAtomicTransactions()}
	 * returns true. Calling this method with true if the underlying ref
	 * database does not support atomic transactions will cause all commands to
	 * fail with {@code
	 * REJECTED_OTHER_REASON}.
	 *
	 * @param atomic
	 *            whether updates should be atomic.
	 * @return {@code this}
	 * @since 4.4
	 */
	public virtual BatchRefUpdate SetAtomic(bool atomic) {
		this.atomic = atomic;
		return this;
	}

	/*
	 * Whether updates should be atomic.
	 *
	 * @return atomic whether updates should be atomic.
	 * @since 4.4
	 */
	public virtual bool IsAtomic() {
		return atomic;
	}

	/*
	 * Set a push certificate associated with this update.
	 * <p>
	 * This usually includes commands to update the refs in this batch, but is not
	 * required to.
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
	 * This usually includes commands to update the refs in this batch, but is not
	 * required to.
	 *
	 * @return push certificate, may be null.
	 * @since 4.1
	 */
	protected internal virtual PushCertificate GetPushCertificate() {
		return pushCert;
	}

	/*
	 * Get commands this update will process.
	 *
	 * @return commands this update will process.
	 */
	public virtual List<ReceiveCommand> GetCommands() {
		return Collections.UnmodifiableList<ReceiveCommand>(commands);
	}

	/*
	 * Add a single command to this batch update.
	 *
	 * @param cmd
	 *            the command to add, must not be null.
	 * @return {@code this}.
	 */
	public virtual BatchRefUpdate AddCommand(ReceiveCommand cmd) {
		commands.Add(cmd);
		return this;
	}

	/*
	 * Add commands to this batch update.
	 *
	 * @param cmd
	 *            the commands to add, must not be null.
	 * @return {@code this}.
	 */
	public virtual BatchRefUpdate AddCommand(params ReceiveCommand[] cmd) {
		return AddCommand(Arrays.AsList<ReceiveCommand>(cmd));
	}

	/*
	 * Add commands to this batch update.
	 *
	 * @param cmd
	 *            the commands to add, must not be null.
	 * @return {@code this}.
	 */
	public virtual BatchRefUpdate AddCommand(Collection<ReceiveCommand> cmd) {
		commands.AddAll(cmd);
		return this;
	}

	/*
	 * Gets the list of option strings associated with this update.
	 *
	 * @return push options that were passed to {@link #execute}; prior to calling
	 *         {@link #execute}, always returns null.
	 * @since 4.5
	 */
	public virtual List<string> GetPushOptions() {
		return pushOptions;
	}

	/*
	 * Set push options associated with this update.
	 * <p>
	 * Implementations must call this at the top of {@link #execute(RevWalk,
	 * ProgressMonitor, List)}.
	 *
	 * @param options options passed to {@code execute}.
	 * @since 4.9
	 */
	protected internal virtual void SetPushOptions(List<string> options) {
		pushOptions = options;
	}

	/*
	 * Get list of timestamps the batch must wait for.
	 *
	 * @return list of timestamps the batch must wait for.
	 * @since 4.6
	 */
	public virtual List<ProposedTimestamp> GetProposedTimestamps() {
		if (timestamps != null) {
			return Collections.UnmodifiableList<ProposedTimestamp>(timestamps);
		}
		return Collections.EmptyList<ProposedTimestamp>();
	}

	/*
	 * Request the batch to wait for the affected timestamps to resolve.
	 *
	 * @param ts
	 *            a {@link org.eclipse.jgit.util.time.ProposedTimestamp} object.
	 * @return {@code this}.
	 * @since 4.6
	 */
	public virtual BatchRefUpdate AddProposedTimestamp(ProposedTimestamp ts) {
		if (timestamps == null) {
			timestamps = new ArrayList<ProposedTimestamp>(4);
		}
		timestamps.Add(ts);
		return this;
	}

	/*
	 * Execute this batch update.
	 * <p>
	 * The default implementation of this method performs a sequential reference
	 * update over each reference.
	 * <p>
	 * Implementations must respect the atomicity requirements of the underlying
	 * database as described in {@link #setAtomic(boolean)} and
	 * {@link org.eclipse.jgit.lib.RefDatabase#performsAtomicTransactions()}.
	 *
	 * @param walk
	 *            a RevWalk to parse tags in case the storage system wants to
	 *            store them pre-peeled, a common performance optimization.
	 * @param monitor
	 *            progress monitor to receive update status on.
	 * @param options
	 *            a list of option strings; set null to execute without
	 * @throws java.io.IOException
	 *             the database is unable to accept the update. Individual
	 *             command status must be tested to determine if there is a
	 *             partial failure, or a total failure.
	 * @since 4.5
	 */
	public virtual void Execute(RevWalk walk, ProgressMonitor monitor, List<string> options) {
		if (atomic && !refdb.PerformsAtomicTransactions()) {
			foreach (ReceiveCommand c in commands) {
				if (c.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
					c.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, JGitText.Get().atomicRefUpdatesNotSupported);
				}
			}
			return;
		}
		if (!BlockUntilTimestamps(MAX_WAIT)) {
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
				if (cmd.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
					if (IsMissing(walk, cmd.GetOldId()) || IsMissing(walk, cmd.GetNewId())) {
						cmd.SetResult(ReceiveCommand.Result.REJECTED_MISSING_OBJECT);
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
				cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, MessageFormat.Format(JGitText.Get().lockError, err.Message));
			}
		}
		if (!commands2.IsEmpty()) {
			// Perform updates that may require more room in the name space
			foreach (ReceiveCommand cmd in commands2) {
				try {
					if (cmd.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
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
					cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, MessageFormat.Format(JGitText.Get().lockError, err.Message));
				}
				finally {
					monitor.Update(1);
				}
			}
		}
		monitor.EndTask();
	}

	/*
	 * Get the ref database associated with this update.
	 *
	 * @return the ref database.
	 * @since 6.6
	 */
	public virtual RefDatabase GetRefDatabase() {
		return refdb;
	}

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

	/*
	 * Wait for timestamps to be in the past, aborting commands on timeout.
	 *
	 * @param maxWait
	 *            maximum amount of time to wait for timestamps to resolve.
	 * @return true if timestamps were successfully waited for; false if
	 *         commands were aborted.
	 * @since 4.6
	 */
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
				if (c.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
					c.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, msg);
				}
			}
			return false;
		}
		catch (System.Threading.ThreadInterruptedException e) {
			string msg = JGitText.Get().timeIsUncertain;
			foreach (ReceiveCommand c in commands) {
				if (c.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
					c.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON, msg);
				}
			}
			return false;
		}
	}

	/*
	 * Execute this batch update without option strings.
	 *
	 * @param walk
	 *            a RevWalk to parse tags in case the storage system wants to
	 *            store them pre-peeled, a common performance optimization.
	 * @param monitor
	 *            progress monitor to receive update status on.
	 * @throws java.io.IOException
	 *             the database is unable to accept the update. Individual
	 *             command status must be tested to determine if there is a
	 *             partial failure, or a total failure.
	 */
	public virtual void Execute(RevWalk walk, ProgressMonitor monitor) {
		Execute(walk, monitor, null);
	}

	/*
	 * Get all path prefixes of a ref name.
	 *
	 * @param name
	 *            ref name.
	 * @return path prefixes of the ref name. For {@code refs/heads/foo}, returns
	 *         {@code refs} and {@code refs/heads}.
	 * @since 4.9
	 */
	protected internal static Collection<string> GetPrefixes(string name) {
		Collection<string> ret = new HashSet<string>();
		AddPrefixesTo(name, ret);
		return ret;
	}

	/*
	 * Add prefixes of a ref name to an existing collection.
	 *
	 * @param name
	 *            ref name.
	 * @param out
	 *            path prefixes of the ref name. For {@code refs/heads/foo},
	 *            returns {@code refs} and {@code refs/heads}.
	 * @since 4.9
	 */
	protected internal static void AddPrefixesTo(string name, Collection<string> @out) {
		int p1 = name.IndexOfOrdinal('/');
		while (p1 > 0) {
			@out.Add(name.SubstringTo(0, p1));
			p1 = name.IndexOfOrdinal('/', p1 + 1);
		}
	}

	/*
	 * Create a new RefUpdate copying the batch settings.
	 *
	 * @param cmd
	 *            specific command the update should be created to copy.
	 * @return a single reference update command.
	 * @throws java.io.IOException
	 *             the reference database cannot make a new update object for
	 *             the given reference.
	 */
	protected internal virtual RefUpdate NewUpdate(ReceiveCommand cmd) {
		RefUpdate ru = refdb.NewUpdate(cmd.GetRefName(), false);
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
			if (!ObjectId.ZeroId().Equals(cmd.GetOldId())) {
				ru.SetExpectedOldObjectId(cmd.GetOldId());
			}
			ru.SetForceUpdate(true);
			return ru;
		case 0 /* CREATE */:
		case 1 /* UPDATE */:
		case 2 /* UPDATE_NONFASTFORWARD */:
		default:
			ru.SetForceUpdate(IsAllowNonFastForwards());
			ru.SetExpectedOldObjectId(cmd.GetOldId());
			ru.SetNewObjectId(cmd.GetNewId());
			return ru;
		}
	}

	/*
	 * Check whether reflog is disabled for a command.
	 *
	 * @param cmd
	 *            specific command.
	 * @return whether the reflog is disabled, taking into account the state from
	 *         this instance as well as overrides in the given command.
	 * @since 4.9
	 */
	protected internal virtual bool IsRefLogDisabled(ReceiveCommand cmd) {
		return cmd.HasCustomRefLog() ? cmd.IsRefLogDisabled() : IsRefLogDisabled();
	}

	/*
	 * Get reflog message for a command.
	 *
	 * @param cmd
	 *            specific command.
	 * @return reflog message, taking into account the state from this instance as
	 *         well as overrides in the given command.
	 * @since 4.9
	 */
	protected internal virtual string GetRefLogMessage(ReceiveCommand cmd) {
		return cmd.HasCustomRefLog() ? cmd.GetRefLogMessage() : GetRefLogMessage();
	}

	/*
	 * Check whether the reflog message for a command should include the result.
	 *
	 * @param cmd
	 *            specific command.
	 * @return whether the reflog message should show the result, taking into
	 *         account the state from this instance as well as overrides in the
	 *         given command.
	 * @since 4.9
	 */
	protected internal virtual bool IsRefLogIncludingResult(ReceiveCommand cmd) {
		return cmd.HasCustomRefLog() ? cmd.IsRefLogIncludingResult() : IsRefLogIncludingResult();
	}

	/*
	 * Check whether the reflog for a command should be written regardless of repo
	 * defaults.
	 *
	 * @param cmd
	 *            specific command.
	 * @return whether force writing is enabled.
	 * @since 4.9
	 */
	protected internal virtual bool IsForceRefLog(ReceiveCommand cmd) {
		bool? isForceRefLog = cmd.IsForceRefLog();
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
			if (cmd.GetMessage() != null) {
				r.Append(": ").Append(cmd.GetMessage());
				//$NON-NLS-1$
			}
			r.Append(")\n");
			//$NON-NLS-1$
		}
		return r.Append(']').ToString();
	}
}
