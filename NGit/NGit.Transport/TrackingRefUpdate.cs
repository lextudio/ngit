/*
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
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
using Constants = NGit.Constants;
using ObjectId = NGit.ObjectId;
using RefUpdate = NGit.RefUpdate;

/// <summary>Update of a locally stored tracking branch.</summary>
public class TrackingRefUpdate {
	private readonly string remoteName;

	internal readonly string localName;

	internal bool forceUpdate;

	internal ObjectId oldObjectId;

	internal ObjectId newObjectId;

	private RefUpdate.Result result;

	private ReceiveCommand cmd;

	internal TrackingRefUpdate(bool canForceUpdate, string remoteName, string localName, AnyObjectId oldValue, AnyObjectId newValue) {
		this.remoteName = remoteName;
		this.localName = localName;
		this.forceUpdate = canForceUpdate;
		this.oldObjectId = oldValue.Copy();
		this.newObjectId = newValue.Copy();
	}

	/// <summary>Get the name of the remote ref.</summary>
	/// <value>the name used within the remote repository.</value>
	/// <remarks>Usually this is of the form "refs/heads/master".</remarks>
	public virtual string RemoteName => remoteName;

	/// <summary>Get the name of the local tracking ref.</summary>
	/// <value>the name used within this local repository.</value>
	/// <remarks>Usually this is of the form "refs/remotes/origin/master".</remarks>
	public virtual string LocalName => localName;

	/// <summary>Get the new value the ref will be (or was) updated to.</summary>
	/// <value>new value. Null if the caller has not configured it.</value>
	public virtual ObjectId NewObjectId => newObjectId;

	/// <summary>The old value of the ref, prior to the update being attempted.</summary>
	/// <value>the value of the ref prior to the update being attempted.</value>
	/// <remarks>
	/// This value may differ before and after the update method. Initially it is
	/// populated with the value of the ref before the lock is taken, but the old
	/// value may change if someone else modified the ref between the time we
	/// last read it and when the ref was locked for update.
	/// </remarks>
	public virtual ObjectId OldObjectId => oldObjectId;

	/// <summary>Get the status of this update.</summary>
	/// <value>the status of the update.</value>
	public virtual RefUpdate.Result Result => result;

	internal virtual void SetResult(RefUpdate.Result result) {
		this.result = result;
	}

	/// <summary>Get this update wrapped by a ReceiveCommand.</summary>
	/// <returns>this update wrapped by a ReceiveCommand.</returns>
	public virtual ReceiveCommand AsReceiveCommand() {
		if (cmd == null) {
			cmd = new TrackingRefUpdate.Command(this);
		}
		return cmd;
	}

	internal sealed class Command : ReceiveCommand {
		internal Command(TrackingRefUpdate outer_) : base(outer_.oldObjectId, outer_.newObjectId, outer_.localName) {
			this.outer_ = outer_;
		}

		internal bool CanForceUpdate() {
			return outer_.forceUpdate;
		}

		public override void SetResult(RefUpdate.Result status) {
			outer_.result = status;
			base.SetResult(status);
		}

		public override void SetResult(ReceiveCommand.Result status) {
			outer_.result = Decode(status);
			base.SetResult(status);
		}

		public override void SetResult(ReceiveCommand.Result status, string msg) {
			outer_.result = Decode(status);
			base.SetResult(status, msg);
		}

		internal RefUpdate.Result Decode(ReceiveCommand.Result status) {
			switch (status.Ordinal()) {
			case 8 /* OK */:
				if (AnyObjectId.IsEqual(outer_.oldObjectId, outer_.newObjectId)) {
					return RefUpdate.Result.NO_CHANGE;
				}
				switch (GetType().Ordinal()) {
				case 0 /* CREATE */:
					return RefUpdate.Result.NEW;
				case 1 /* UPDATE */:
					return RefUpdate.Result.FAST_FORWARD;
				case 3 /* DELETE */:
				case 2 /* UPDATE_NONFASTFORWARD */:
				default:
					return RefUpdate.Result.FORCED;
				}
				goto case 1 /* REJECTED_NOCREATE */;
			case 1 /* REJECTED_NOCREATE */:
			case 2 /* REJECTED_NODELETE */:
			case 3 /* REJECTED_NONFASTFORWARD */:
				return RefUpdate.Result.REJECTED;
			case 4 /* REJECTED_CURRENT_BRANCH */:
				return RefUpdate.Result.REJECTED_CURRENT_BRANCH;
			case 5 /* REJECTED_MISSING_OBJECT */:
				return RefUpdate.Result.IO_FAILURE;
			case 7 /* LOCK_FAILURE */:
			case 0 /* NOT_ATTEMPTED */:
			case 6 /* REJECTED_OTHER_REASON */:
			default:
				return RefUpdate.Result.LOCK_FAILURE;
			}
		}

		internal readonly TrackingRefUpdate outer_;
	}

	public override string ToString() {
		StringBuilder sb = new StringBuilder();
		sb.Append("TrackingRefUpdate[");
		sb.Append(remoteName);
		sb.Append(" -> ");
		sb.Append(localName);
		if (forceUpdate) {
			sb.Append(" (forced)");
		}
		sb.Append(" ");
		sb.Append(oldObjectId == null ? "" : oldObjectId.Abbreviate(Constants.OBJECT_ID_ABBREV_STRING_LENGTH).Name());
		sb.Append("..");
		sb.Append(newObjectId == null ? "" : newObjectId.Abbreviate(Constants.OBJECT_ID_ABBREV_STRING_LENGTH).Name());
		sb.Append("]");
		return sb.ToString();
	}
}
