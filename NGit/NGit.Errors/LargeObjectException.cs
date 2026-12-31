/*
 * Copyright (C) 2010, Google Inc. and others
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

/// <summary>An object is too big to load into memory as a single byte array.</summary>
public class LargeObjectException : Sharpen.RuntimeException {
	private global::NGit.ObjectId objectId;

	/// <summary>Create a large object exception, where the object isn't known.</summary>
	public LargeObjectException() {
		// Do nothing.
	}

	/// <summary>Create a large object exception, where the object isn't known.</summary>
	/// <param name="cause">the cause</param>
	public LargeObjectException(System.Exception cause) {
		this.InitCause(cause);
	}

	/// <summary>Create a large object exception, naming the object that is too big.</summary>
	/// <param name="id">
	/// identity of the object that is too big to be loaded as a byte
	///            array in this JVM.
	/// </param>
	public LargeObjectException(AnyObjectId id) {
		SetObjectId(id);
	}

	/// <summary>Get identity of the object that is too large; may be null</summary>
	/// <value>identity of the object that is too large; may be null</value>
	public virtual global::NGit.ObjectId ObjectId => objectId;

	/// <summary>Get the hex encoded name of the object, or 'unknown object'</summary>
	/// <value>either the hex encoded name of the object, or 'unknown object'</value>
	protected internal virtual string ObjectName {
		get {
			if (ObjectId != null) {
				return ObjectId.Name();
			}
			return JGitText.Get().unknownObject;
		}
	}

	/// <summary>Set the identity of the object, if its not already set.</summary>
	/// <param name="id">the id of the object that is too large to process.</param>
	public virtual void SetObjectId(AnyObjectId id) {
		if (objectId == null) {
			objectId = id.Copy();
		}
	}

	public override string Message {
		get {
			return MessageFormat.Format(JGitText.Get().largeObjectException, ObjectName);
		}
	}

	/// <summary>An error caused by the JVM being out of heap space.</summary>
	public class OutOfMemory : LargeObjectException {
		/// <summary>Construct a wrapper around the original OutOfMemoryError.</summary>
		/// <param name="cause">the original root cause.</param>
		public OutOfMemory(System.OutOfMemoryException cause) {
			this.InitCause(cause);
		}

		public override string Message {
			get {
				return MessageFormat.Format(JGitText.Get().largeObjectOutOfMemory, ObjectName);
			}
		}
	}

	/// <summary>Object size exceeds JVM limit of 2 GiB per byte array.</summary>
	public class ExceedsByteArrayLimit : LargeObjectException {
		public override string Message {
			get {
				return MessageFormat.Format(JGitText.Get().largeObjectExceedsByteArray, ObjectName);
			}
		}
	}

	/// <summary>Object size exceeds the caller's upper limit.</summary>
	public class ExceedsLimit : LargeObjectException {
		internal readonly long limit;

		internal readonly long size;

		/// <summary>Construct an exception for a particular size being exceeded.</summary>
		/// <param name="limit">the limit the caller imposed on the object.</param>
		/// <param name="size">the actual size of the object.</param>
		public ExceedsLimit(long limit, long size) {
			this.limit = limit;
			this.size = size;
		}

		public override string Message {
			get {
				return MessageFormat.Format(JGitText.Get().largeObjectExceedsLimit, ObjectName, Long.ValueOf(limit), Long.ValueOf(size));
			}
		}
	}
}
