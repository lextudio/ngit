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
using Repository = NGit.Repository;
using Transport = NGit.Transport.Transport;

/*
 * Base class for commands that use a
 * {@link org.eclipse.jgit.transport.Transport} during execution.
 * <p>
 * This class provides standard configuration of a transport for options such as
 * a {@link org.eclipse.jgit.transport.CredentialsProvider}, a timeout, and a
 * {@link org.eclipse.jgit.api.TransportConfigCallback}.
 *
 * @param <C>
 *            concrete type of this {@code GitCommand}
 * @param <T>
 *            the return type of the {@code GitCommand}'s {@code call()} method
 */
public abstract class TransportCommand<C, T> : GitCommand<T> where C : GitCommand<T> {
	/*
	 * Configured credentials provider
	 */
	protected internal CredentialsProvider credentialsProvider;

	/*
	 * Configured transport timeout
	 */
	protected internal int timeout;

	/*
	 * Configured callback for transport configuration
	 */
	protected internal TransportConfigCallback transportConfigCallback;

	/*
	 * <p>Constructor for TransportCommand.</p>
	 *
	 * @param repo a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	protected internal TransportCommand(Repository repo) : base(repo) {
		SetCredentialsProvider(CredentialsProvider.GetDefault());
	}

	/*
	 * Set the <code>credentialsProvider</code>.
	 *
	 * @param credentialsProvider
	 *            the {@link org.eclipse.jgit.transport.CredentialsProvider} to
	 *            use
	 * @return {@code this}
	 */
	public virtual C SetCredentialsProvider(CredentialsProvider credentialsProvider) {
		this.credentialsProvider = credentialsProvider;
		return Self();
	}

	/*
	 * Set <code>timeout</code>.
	 *
	 * @param timeout
	 *            the timeout (in seconds) used for the transport step
	 * @return {@code this}
	 */
	public virtual C SetTimeout(int timeout) {
		this.timeout = timeout;
		return Self();
	}

	/*
	 * Set the <code>TransportConfigCallback</code>.
	 *
	 * @param transportConfigCallback
	 *            if set, the callback will be invoked after the
	 *            {@link org.eclipse.jgit.transport.Transport} has created, but
	 *            before the {@link org.eclipse.jgit.transport.Transport} is
	 *            used. The callback can use this opportunity to set additional
	 *            type-specific configuration on the
	 *            {@link org.eclipse.jgit.transport.Transport} instance.
	 * @return {@code this}
	 */
	public virtual C SetTransportConfigCallback(TransportConfigCallback transportConfigCallback) {
		this.transportConfigCallback = transportConfigCallback;
		return Self();
	}

	/*
	 * Return this command cast to {@code C}
	 *
	 * @return {@code this} cast to {@code C}
	 */
	protected internal C Self() {
		return (C)(object)this;
	}

	/*
	 * Configure transport with credentials provider, timeout, and config
	 * callback
	 *
	 * @param transport
	 *            a {@link org.eclipse.jgit.transport.Transport} object.
	 * @return {@code this}
	 */
	protected internal virtual C Configure(Transport transport) {
		if (credentialsProvider != null) {
			transport.SetCredentialsProvider(credentialsProvider);
		}
		transport.SetTimeout(timeout);
		if (transportConfigCallback != null) {
			transportConfigCallback.Configure(transport);
		}
		return Self();
	}

	/*
	 * Configure a child command with the current configuration set in
	 * {@code this} command
	 *
	 * @param childCommand
	 *            a {@link org.eclipse.jgit.api.TransportCommand} object.
	 * @return {@code this}
	 */
	protected internal virtual C Configure<D, U>(TransportCommand<D, U> childCommand) where D : GitCommand<U> {
		childCommand.SetCredentialsProvider(credentialsProvider);
		childCommand.SetTimeout(timeout);
		childCommand.SetTransportConfigCallback(transportConfigCallback);
		return Self();
	}
}
