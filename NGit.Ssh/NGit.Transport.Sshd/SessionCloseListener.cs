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
[Sharpen.JavaName("SessionCloseListener")]
public interface ISessionCloseListener {
	/// <summary>Invoked when a <see cref="SshdSession"/> has been closed.</summary>
	/// <param name="session">that was closed.</param>
	void SessionClosed(SshdSession session);

	/// <summary>A listener that calls what it is given.</summary>
	public sealed class Handlers : ISessionCloseListener {
		public System.Action<SshdSession> WhenSessionClosed { get; set; }
		public void SessionClosed(SshdSession a0) => WhenSessionClosed?.Invoke(a0);
	}
}

public sealed class SessionCloseListenerLambda(System.Action<SshdSession> body) : ISessionCloseListener {
	public void SessionClosed(SshdSession a0) {
		body(a0);
	}
}
