/*
 * Copyright (C) 2009-2010, Google Inc.
 * Copyright (C) 2009, Robin Rosenberg
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com>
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

/*
 * A RefUpdate combination for renaming a reference.
 * <p>
 * If the source reference is currently pointed to by {@code HEAD}, then the
 * HEAD symbolic reference is updated to point to the new destination.
 */
public abstract class RefRename {
	/* Update operation to read and delete the source reference. */
	protected internal readonly RefUpdate source;

	/* Update operation to create/overwrite the destination reference. */
	protected internal readonly RefUpdate destination;

	private RefUpdate.Result result = RefUpdate.Result.NOT_ATTEMPTED;

	/*
	 * Initialize a new rename operation.
	 *
	 * @param src
	 *            operation to read and delete the source.
	 * @param dst
	 *            operation to create (or overwrite) the destination.
	 */
	protected internal RefRename(RefUpdate src, RefUpdate dst) {
		source = src;
		destination = dst;
		string cmd = "";
		//$NON-NLS-1$
		if (source.Name.StartsWithOrdinal(Constants.R_HEADS) && destination.Name.StartsWithOrdinal(Constants.R_HEADS)) {
			cmd = "Branch: ";
		}
		//$NON-NLS-1$
		RefLogMessage = cmd + "renamed " + Repository.ShortenRefName(source.Name) + " to " + Repository.ShortenRefName(destination.Name);
	}

	/*
	 * Get identity of the user making the change in the reflog.
	 *
	 * @return identity of the user making the change in the reflog.
	 */
	public virtual PersonIdent RefLogIdent {
		get {
			return destination.RefLogIdent;
		}
		/*
		 * Set the identity of the user appearing in the reflog.
		 * <p>
		 * The timestamp portion of the identity is ignored. A new identity with the
		 * current timestamp will be created automatically when the rename occurs
		 * and the log record is written.
		 *
		 * @param pi
		 *            identity of the user. If null the identity will be
		 *            automatically determined based on the repository
		 *            configuration.
		 */
		set {
			destination.SetRefLogIdent(value);
		}
	}

	/*
	 * Get the message to include in the reflog.
	 *
	 * @return message the caller wants to include in the reflog; null if the
	 *         rename should not be logged.
	 */
	public virtual string RefLogMessage {
		get {
			return destination.RefLogMessage;
		}
		/*
		 * Set the message to include in the reflog.
		 *
		 * @param msg
		 *            the message to describe this change.
		 */
		set {
			if (value == null) {
				DisableRefLog();
			}
			else {
				destination.SetRefLogMessage(value, false);
			}
		}
	}

	/*
	 * Don't record this rename in the ref's associated reflog.
	 */
	public virtual void DisableRefLog() {
		destination.SetRefLogMessage("", false);
		//$NON-NLS-1$
	}

	/*
	 * Get result of rename operation
	 *
	 * @return result of rename operation
	 */
	public virtual RefUpdate.Result Result => result;

	/*
	 * Rename
	 *
	 * @return the result of the new ref update
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual RefUpdate.Result Rename() {
		try {
			result = DoRename();
			return result;
		}
		catch (System.IO.IOException err) {
			result = RefUpdate.Result.IO_FAILURE;
			throw err;
		}
	}

	/*
	 * Do the actual rename
	 *
	 * @return the result of the rename operation.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal abstract RefUpdate.Result DoRename();

	/*
	 * Whether the {@code Constants#HEAD} reference needs to be linked to the
	 * new destination name.
	 *
	 * @return true if the {@code Constants#HEAD} reference needs to be linked
	 *         to the new destination name.
	 * @throws java.io.IOException
	 *             the current value of {@code HEAD} cannot be read.
	 */
	protected internal virtual bool NeedToUpdateHEAD() {
		Ref head = source.RefDatabase.ExactRef(Constants.HEAD);
		if (head != null && head.IsSymbolic) {
			head = head.Target;
			return head.Name.Equals(source.Name);
		}
		return false;
	}
}
