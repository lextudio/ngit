/*
 * Copyright (C) 2021 Thomas Wolf <thomas.wolf@paranor.ch> and others.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>
/// A <c>PackLock</c> describes a <c>.keep</c> file that holds a pack in place.
/// If <see cref="PackParser.Parse"/> creates
/// such a pack lock, it returns the lock so that it can be unlocked once the
/// pack doesn't need a <c>.keep</c> file anymore.
/// </summary>
[Sharpen.JavaName("PackLock")]
public interface IPackLock {
	/// <summary>Remove the <c>.keep</c> file that holds a pack in place.</summary>
	/// <exception cref="System.IO.IOException">if deletion of the <c>.keep</c> file failed</exception>
	void Unlock();
}

public sealed class PackLockLambda(System.Action body) : IPackLock {
	public void Unlock() {
		body();
	}
}
