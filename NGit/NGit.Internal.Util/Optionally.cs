/*
 * Copyright (c) 2023 Qualcomm Innovation Center, Inc.
 * and other copyright owners as documented in the project's IP log.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Util;

using Sharpen;

/*
 * Interface representing a reference to a potentially mutable optional object.
 *
 * @param <T>
 *            type of the mutable optional object
 *
 * @since 6.7
 */
public interface Optionally<T> {
	/*
	 * Clear the object
	 */
	void Clear();

	/*
	 * Get an Optional representing the current state of the object
	 *
	 * @return the mutable optional object
	 */
	global::Sharpen.Optional<T> Optional { get; }
}

public static class Optionally {
	/*
	 * A permanently empty Optionally
	 *
	 * @param <T>
	 *            type of the mutable optional object
	 *
	 */
	public class Empty<T> : Optionally<T> {
		public virtual void Clear() {
			// empty
		}

		public virtual global::Sharpen.Optional<T> Optional => global::Sharpen.Optional.Empty<T>();
	}

	/*
	 * A permanent(hard) reference to an object
	 *
	 * @param <T>
	 *            type of the mutable optional object
	 *
	 */
	public class Hard<T> : Optionally<T> {
		/*
		 * The mutable optional object
		 */
		protected internal global::Sharpen.Optional<T> optional;

		/*
		 * @param element
		 *            the mutable optional object
		 */
		public Hard(T element) {
			optional = global::Sharpen.Optional.OfNullable<T>(element);
		}

		public virtual void Clear() {
			optional = global::Sharpen.Optional.Empty<T>();
		}

		public virtual global::Sharpen.Optional<T> Optional => optional;
	}

	/*
	 * A SoftReference Optionally
	 *
	 * @param <T>
	 *            type of the mutable optional object
	 *
	 */
	public class Soft<T> : SoftReference<T>, Optionally<T> {
		/*
		 * @param t
		 *            the mutable optional object
		 */
		public Soft(T t) : base(t) {
		}

		public virtual global::Sharpen.Optional<T> Optional => global::Sharpen.Optional.OfNullable<T>(Get());
	}

	/*
	 * Get empty Optionally
	 *
	 * @param <T>
	 *            type of the empty Optionally
	 * @return the empty Optionally
	 */
	public static Optionally<T> DoEmpty<T>() {
		return new Optionally.Empty<T>();
	}
}
