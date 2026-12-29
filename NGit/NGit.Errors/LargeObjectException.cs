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
using ObjectId = NGit.ObjectId;

/*
 * An object is too big to load into memory as a single byte array.
 */
public class LargeObjectException : Sharpen.RuntimeException {
	private ObjectId objectId;

	/*
	 * Create a large object exception, where the object isn't known.
	 */
	public LargeObjectException() {
		// Do nothing.
	}

	/*
	 * Create a large object exception, where the object isn't known.
	 *
	 * @param cause
	 *            the cause
	 * @since 4.10
	 */
	public LargeObjectException(System.Exception cause) {
		this.InitCause(cause);
	}

	/*
	 * Create a large object exception, naming the object that is too big.
	 *
	 * @param id
	 *            identity of the object that is too big to be loaded as a byte
	 *            array in this JVM.
	 */
	public LargeObjectException(AnyObjectId id) {
		SetObjectId(id);
	}

	/*
	 * Get identity of the object that is too large; may be null
	 *
	 * @return identity of the object that is too large; may be null
	 */
	public virtual ObjectId GetObjectId() {
		return objectId;
	}

	/*
	 * Get the hex encoded name of the object, or 'unknown object'
	 *
	 * @return either the hex encoded name of the object, or 'unknown object'
	 */
	protected internal virtual string GetObjectName() {
		if (GetObjectId() != null) {
			return GetObjectId().Name();
		}
		return JGitText.Get().unknownObject;
	}

	/*
	 * Set the identity of the object, if its not already set.
	 *
	 * @param id
	 *            the id of the object that is too large to process.
	 */
	public virtual void SetObjectId(AnyObjectId id) {
		if (objectId == null) {
			objectId = id.Copy();
		}
	}

	public override string Message {
		get {
			return MessageFormat.Format(JGitText.Get().largeObjectException, GetObjectName());
		}
	}

	/* An error caused by the JVM being out of heap space. */
	public class OutOfMemory : LargeObjectException {
		/*
		 * Construct a wrapper around the original OutOfMemoryError.
		 *
		 * @param cause
		 *            the original root cause.
		 */
		public OutOfMemory(System.OutOfMemoryException cause) {
			this.InitCause(cause);
		}

		public override string Message {
			get {
				return MessageFormat.Format(JGitText.Get().largeObjectOutOfMemory, GetObjectName());
			}
		}
	}

	/* Object size exceeds JVM limit of 2 GiB per byte array. */
	public class ExceedsByteArrayLimit : LargeObjectException {
		public override string Message {
			get {
				return MessageFormat.Format(JGitText.Get().largeObjectExceedsByteArray, GetObjectName());
			}
		}
	}

	/* Object size exceeds the caller's upper limit. */
	public class ExceedsLimit : LargeObjectException {
		internal readonly long limit;

		internal readonly long size;

		/*
		 * Construct an exception for a particular size being exceeded.
		 *
		 * @param limit
		 *            the limit the caller imposed on the object.
		 * @param size
		 *            the actual size of the object.
		 */
		public ExceedsLimit(long limit, long size) {
			this.limit = limit;
			this.size = size;
		}

		public override string Message {
			get {
				return MessageFormat.Format(JGitText.Get().largeObjectExceedsLimit, GetObjectName(), Long.ValueOf(limit), Long.ValueOf(size));
			}
		}
	}
}
