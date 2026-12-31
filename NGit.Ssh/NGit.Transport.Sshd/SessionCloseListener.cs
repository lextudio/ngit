/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;

/// <summary>
/// A <c>SessionCloseListener</c> is invoked when a <see cref="SshdSession"/> is
/// closed.
/// </summary>
public interface SessionCloseListener {
	/// <summary>Invoked when a <see cref="SshdSession"/> has been closed.</summary>
	/// <param name="session">that was closed.</param>
	void SessionClosed(SshdSession session);
}

public sealed class SessionCloseListenerLambda(System.Action<SshdSession> body) : SessionCloseListener {
	public void SessionClosed(SshdSession a0) {
		body(a0);
	}
}
