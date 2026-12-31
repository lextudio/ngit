/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2008, Jonas Fonseca <fonseca@diku.dk>
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2007, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using JGitText = NGit.Internal.JGitText;
using ObjectChecker = NGit.ObjectChecker;
using ObjectId = NGit.ObjectId;

/// <summary>Exception thrown when an object cannot be read from Git.</summary>
public class CorruptObjectException : System.IO.IOException {
	private ObjectChecker.ErrorType errorType;

	/// <summary>Report a specific error condition discovered in an object.</summary>
	/// <param name="type">type of error</param>
	/// <param name="id">identity of the bad object</param>
	/// <param name="why">description of the error.</param>
	public CorruptObjectException(ObjectChecker.ErrorType type, AnyObjectId id, string why) : base(MessageFormat.Format(JGitText.Get().objectIsCorrupt3, type.MessageId, id.Name(), why)) {
		this.errorType = type;
	}

	/// <summary>
	/// Construct a CorruptObjectException for reporting a problem specified
	/// object id
	/// </summary>
	/// <param name="id">a <see cref="AnyObjectId"/></param>
	/// <param name="why">error message</param>
	public CorruptObjectException(AnyObjectId id, string why) : base(MessageFormat.Format(JGitText.Get().objectIsCorrupt, id.Name(), why)) {
	}

	/// <summary>
	/// Construct a CorruptObjectException for reporting a problem specified
	/// object id
	/// </summary>
	/// <param name="id">a <see cref="ObjectId"/></param>
	/// <param name="why">error message</param>
	public CorruptObjectException(ObjectId id, string why) : base(MessageFormat.Format(JGitText.Get().objectIsCorrupt, id.Name(), why)) {
	}

	/// <summary>
	/// Construct a CorruptObjectException for reporting a problem not associated
	/// with a specific object id.
	/// </summary>
	/// <param name="why">error message</param>
	public CorruptObjectException(string why) : base(why) {
	}

	/// <summary>
	/// Construct a CorruptObjectException for reporting a problem not associated
	/// with a specific object id.
	/// </summary>
	/// <param name="why">message describing the corruption.</param>
	/// <param name="cause">optional root cause exception</param>
	public CorruptObjectException(string why, System.Exception cause) : base(why) {
		this.InitCause(cause);
	}

	/// <summary>
	/// Specific error condition identified by
	/// <see cref="ObjectChecker"/>.
	/// </summary>
	/// <value>error condition or null.</value>
	public virtual ObjectChecker.ErrorType ErrorType => errorType;
}
