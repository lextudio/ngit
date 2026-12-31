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

/// <summary>A RefUpdate combination for renaming a reference.</summary>
/// <remarks>
/// If the source reference is currently pointed to by <c>HEAD</c>, then the
/// HEAD symbolic reference is updated to point to the new destination.
/// </remarks>
public abstract class RefRename {
	/// <summary>Update operation to read and delete the source reference.</summary>
	protected internal readonly RefUpdate source;

	/// <summary>Update operation to create/overwrite the destination reference.</summary>
	protected internal readonly RefUpdate destination;

	private RefUpdate.Result result = RefUpdate.Result.NOT_ATTEMPTED;

	/// <summary>Initialize a new rename operation.</summary>
	/// <param name="src">operation to read and delete the source.</param>
	/// <param name="dst">operation to create (or overwrite) the destination.</param>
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

	/// <summary>Get identity of the user making the change in the reflog.</summary>
	/// <value>identity of the user making the change in the reflog.</value>
	public virtual PersonIdent RefLogIdent {
		get {
			return destination.RefLogIdent;
		}
		set {
			destination.SetRefLogIdent(value);
		}
	}

	/// <summary>Get the message to include in the reflog.</summary>
	/// <value>
	/// message the caller wants to include in the reflog; null if the
	///         rename should not be logged.
	/// </value>
	public virtual string RefLogMessage {
		get {
			return destination.RefLogMessage;
		}
		set {
			if (value == null) {
				DisableRefLog();
			}
			else {
				destination.SetRefLogMessage(value, false);
			}
		}
	}

	/// <summary>Don't record this rename in the ref's associated reflog.</summary>
	public virtual void DisableRefLog() {
		destination.SetRefLogMessage("", false);
		//$NON-NLS-1$
	}

	/// <summary>Get result of rename operation</summary>
	/// <value>result of rename operation</value>
	public virtual RefUpdate.Result Result => result;

	/// <summary>Rename</summary>
	/// <returns>the result of the new ref update</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>Do the actual rename</summary>
	/// <returns>the result of the rename operation.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal abstract RefUpdate.Result DoRename();

	/// <summary>
	/// Whether the <c>Constants#HEAD</c> reference needs to be linked to the
	/// new destination name.
	/// </summary>
	/// <returns>
	/// true if the <c>Constants#HEAD</c> reference needs to be linked
	///         to the new destination name.
	/// </returns>
	/// <exception cref="System.IO.IOException">the current value of <c>HEAD</c> cannot be read.</exception>
	protected internal virtual bool NeedToUpdateHEAD() {
		Ref head = source.RefDatabase.ExactRef(Constants.HEAD);
		if (head != null && head.IsSymbolic) {
			head = head.Target;
			return head.Name.Equals(source.Name);
		}
		return false;
	}
}
