/*
 * Copyright (C) 2011, GitHub Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using Transport = NGit.Transport.Transport;

/// <summary>
/// Base class for commands that use a
/// <see cref="Transport"/> during execution.
/// </summary>
/// <typeparam name="C">concrete type of this <c>GitCommand</c></typeparam>
/// <typeparam name="T">the return type of the <c>GitCommand</c>'s <c>call()</c> method</typeparam>
/// <remarks>
/// This class provides standard configuration of a transport for options such as
/// a <see cref="CredentialsProvider"/>, a timeout, and a
/// <see cref="ITransportConfigCallback"/>.
/// </remarks>
public abstract class TransportCommand<C, T> : GitCommand<T> where C : GitCommand<T> {
	/// <summary>Configured credentials provider</summary>
	protected internal CredentialsProvider credentialsProvider;

	/// <summary>Configured transport timeout</summary>
	protected internal int timeout;

	/// <summary>Configured callback for transport configuration</summary>
	protected internal ITransportConfigCallback transportConfigCallback;

	/// <summary>Constructor for TransportCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	protected internal TransportCommand(global::NGit.Repository repo) : base(repo) {
		SetCredentialsProvider(CredentialsProvider.GetDefault());
	}

	/// <summary>Set the <c>credentialsProvider</c>.</summary>
	/// <param name="credentialsProvider">
	/// the <see cref="CredentialsProvider"/> to
	///            use
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual C SetCredentialsProvider(CredentialsProvider credentialsProvider) {
		this.credentialsProvider = credentialsProvider;
		return Self();
	}

	/// <summary>Set <c>timeout</c>.</summary>
	/// <param name="timeout">the timeout (in seconds) used for the transport step</param>
	/// <returns><c>this</c></returns>
	public virtual C SetTimeout(int timeout) {
		this.timeout = timeout;
		return Self();
	}

	/// <summary>Set the <c>TransportConfigCallback</c>.</summary>
	/// <param name="transportConfigCallback">
	/// if set, the callback will be invoked after the
	///            <see cref="Transport"/> has created, but
	///            before the <see cref="Transport"/> is
	///            used. The callback can use this opportunity to set additional
	///            type-specific configuration on the
	///            <see cref="Transport"/> instance.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual C SetTransportConfigCallback(ITransportConfigCallback transportConfigCallback) {
		this.transportConfigCallback = transportConfigCallback;
		return Self();
	}

	/// <summary>Return this command cast to <c>C</c></summary>
	/// <returns><c>this</c> cast to <c>C</c></returns>
	protected internal C Self() {
		return (C)(object)this;
	}

	/// <summary>
	/// Configure transport with credentials provider, timeout, and config
	/// callback
	/// </summary>
	/// <param name="transport">a <see cref="Transport"/> object.</param>
	/// <returns><c>this</c></returns>
	protected internal virtual C Configure(Transport transport) {
		if (credentialsProvider != null) {
			transport.CredentialsProvider = credentialsProvider;
		}
		transport.Timeout = timeout;
		if (transportConfigCallback != null) {
			transportConfigCallback.Configure(transport);
		}
		return Self();
	}

	/// <summary>
	/// Configure a child command with the current configuration set in
	/// <c>this</c> command
	/// </summary>
	/// <param name="childCommand">a <see cref="TransportCommand{C,T}"/> object.</param>
	/// <returns><c>this</c></returns>
	protected internal virtual C Configure<D, U>(TransportCommand<D, U> childCommand) where D : GitCommand<U> {
		childCommand.SetCredentialsProvider(credentialsProvider);
		childCommand.SetTimeout(timeout);
		childCommand.SetTransportConfigCallback(transportConfigCallback);
		return Self();
	}
}
