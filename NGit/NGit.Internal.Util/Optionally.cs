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

/// <summary>Interface representing a reference to a potentially mutable optional object.</summary>
/// <typeparam name="T">type of the mutable optional object</typeparam>
[Sharpen.JavaName("Optionally")]
public interface IOptionally<T> {
	/// <summary>Clear the object</summary>
	void Clear();

	/// <summary>Get an Optional representing the current state of the object</summary>
	/// <value>the mutable optional object</value>
	global::Sharpen.Optional<T> Optional { get; }
}

public static class IOptionally {
	/// <summary>A permanently empty Optionally</summary>
	/// <typeparam name="T">type of the mutable optional object</typeparam>
	public class Empty<T> : IOptionally<T> {
		public virtual void Clear() {
			// empty
		}

		public virtual global::Sharpen.Optional<T> Optional => global::Sharpen.Optional.Empty<T>();
	}

	/// <summary>A permanent(hard) reference to an object</summary>
	/// <typeparam name="T">type of the mutable optional object</typeparam>
	public class Hard<T> : IOptionally<T> {
		/// <summary>The mutable optional object</summary>
		protected internal global::Sharpen.Optional<T> optional;

		/// <param name="element">the mutable optional object</param>
		public Hard(T element) {
			optional = global::Sharpen.Optional.OfNullable<T>(element);
		}

		public virtual void Clear() {
			optional = global::Sharpen.Optional.Empty<T>();
		}

		public virtual global::Sharpen.Optional<T> Optional => optional;
	}

	/// <summary>A SoftReference Optionally</summary>
	/// <typeparam name="T">type of the mutable optional object</typeparam>
	public class Soft<T> : SoftReference<T>, IOptionally<T> {
		/// <param name="t">the mutable optional object</param>
		public Soft(T t) : base(t) {
		}

		public virtual global::Sharpen.Optional<T> Optional => global::Sharpen.Optional.OfNullable<T>(Get());
	}

	/// <summary>Get empty Optionally</summary>
	/// <typeparam name="T">type of the empty Optionally</typeparam>
	/// <returns>the empty Optionally</returns>
	public static IOptionally<T> DoEmpty<T>() {
		return new IOptionally.Empty<T>();
	}
}
