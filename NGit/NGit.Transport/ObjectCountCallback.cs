/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;

/// <summary>A callback to tell caller the count of objects ASAP.</summary>
[Sharpen.JavaName("ObjectCountCallback")]
public interface IObjectCountCallback {
	/// <summary>
	/// Invoked when the
	/// <see cref="PackWriter"/> has counted the
	/// objects to be written to pack.
	/// </summary>
	/// <param name="objectCount">the count of the objects.</param>
	/// <exception cref="WriteAbortedException">to indicate that the write operation should be aborted.</exception>
	/// <remarks>
	/// <para>
	/// An <c>ObjectCountCallback</c> can use this information to decide whether
	/// the
	/// <see cref="PackWriter.WritePack"/>
	/// operation should be aborted.
	/// </para><para>
	/// This callback will be called exactly once.</para>
	/// </remarks>
	void SetObjectCount(long objectCount);
}

public sealed class ObjectCountCallbackLambda(System.Action<long> body) : IObjectCountCallback {
	public void SetObjectCount(long a0) {
		body(a0);
	}
}
