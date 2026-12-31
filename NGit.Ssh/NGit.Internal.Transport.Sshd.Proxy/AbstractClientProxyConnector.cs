/*
 * Copyright (C) 2018, 2026 Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Proxy;

using Sharpen;
using Buffer = SshdSharp.Common.Util.Buffer.Buffer;
using IClientSession = SshdSharp.Client.Session.IClientSession;
using IIoSession = SshdSharp.Common.Io.IIoSession;
using IReadable = SshdSharp.Common.Util.IReadable;
using JGitClientSession = NGit.Internal.Transport.Sshd.JGitClientSession;

/// <summary>Basic common functionality for a <see cref="IStatefulProxyConnector"/>.</summary>
public abstract class AbstractClientProxyConnector : IStatefulProxyConnector {
	[Sharpen.JavaName("ThrowingConsumer")]
	internal interface IThrowingConsumer<T> {
		void Consume(T arg);
	}

	internal sealed class ThrowingConsumerLambda<T>(System.Action<T> body) : IThrowingConsumer<T> {
		public void Consume(T a0) {
			body(a0);
		}
	}

	[Sharpen.JavaName("DEFAULT_PROXY_TIMEOUT_NANOS")] private static readonly long DefaultProxyTimeoutNanos = TimeUnit.SECONDS.ToNanos(30L);

	/// <summary>Guards <c>done</c> and <c>bufferedCommands</c>.</summary>
	private readonly object @lock = new object();

	private bool done;

	private List<Callable<object>> bufferedCommands = new ArrayList<Callable<object>>();

	private AtomicReference<Runnable> unregister = new AtomicReference<Runnable>();

	private long remainingProxyProtocolTime = DefaultProxyTimeoutNanos;

	private long lastProxyOperationTime = 0L;

	private AbstractClientProxyConnector.IThrowingConsumer<IReadable> trailingDataHandler;

	/// <summary>The ultimate remote address to connect to.</summary>
	protected internal readonly InetSocketAddress remoteAddress;

	/// <summary>The proxy address.</summary>
	protected internal readonly InetSocketAddress proxyAddress;

	/// <summary>The user to authenticate at the proxy with.</summary>
	protected internal string proxyUser;

	/// <summary>The password to use for authentication at the proxy.</summary>
	protected internal char[] proxyPassword;

	/// <summary>Creates a new <see cref="AbstractClientProxyConnector"/>.</summary>
	/// <param name="proxyAddress">of the proxy server we're connecting to</param>
	/// <param name="remoteAddress">of the target server to connect to</param>
	/// <param name="proxyUser">to authenticate at the proxy with; may be <c>null</c></param>
	/// <param name="proxyPassword">to authenticate at the proxy with; may be <c>null</c></param>
	public AbstractClientProxyConnector(InetSocketAddress proxyAddress, InetSocketAddress remoteAddress, string proxyUser, char[] proxyPassword) {
		this.proxyAddress = proxyAddress;
		this.remoteAddress = remoteAddress;
		this.proxyUser = proxyUser;
		this.proxyPassword = proxyPassword == null ? new char[0] : proxyPassword;
	}

	/// <summary>
	/// Initializes this instance. Installs itself as proxy handler on the
	/// session.
	/// </summary>
	/// <param name="session">to initialize for</param>
	protected internal virtual void Init(IClientSession session) {
		long millis = session.GetLongProperty(IStatefulProxyConnector.TimeoutProperty, 0);
		remainingProxyProtocolTime = (millis > 0) ? TimeUnit.MILLISECONDS.ToNanos(millis) : DefaultProxyTimeoutNanos;
		if (session is JGitClientSession) {
			JGitClientSession s = (JGitClientSession)session;
			unregister.Set(new RunnableLambda(() => s.SetProxyHandler(null)));
			trailingDataHandler = new AbstractClientProxyConnector.ThrowingConsumerLambda<IReadable>((arg0) => s.MessageReceived(arg0));
			s.SetProxyHandler(this);
		}
		else {
			// Internal error, no translation
			throw new System.InvalidOperationException("Not a JGit session: " + session.GetType().GetName());
			//$NON-NLS-1$
		}
	}

	/// <summary>Obtains the timeout for the whole rest of the proxy connection protocol.</summary>
	/// <value>the timeout in milliseconds, always &gt; 0L</value>
	protected internal virtual long Timeout {
		get {
			long last = lastProxyOperationTime;
			long now = JavaSystem.NanoTime();
			lastProxyOperationTime = now;
			long remaining = remainingProxyProtocolTime;
			if (last != 0L) {
				long elapsed = now - last;
				remaining -= elapsed;
				remainingProxyProtocolTime = remaining;
			}
			return JavaMath.Max(remaining / 1_000_000L, 10L);
			// Give it grace period.
		}
	}

	/// <summary>
	/// Adjusts the timeout calculation to not account of elapsed time since the
	/// last time the timeout was gotten. Can be used for instance to ignore time
	/// spent in user dialogs be counted against the overall proxy connection
	/// protocol timeout.
	/// </summary>
	protected internal virtual void AdjustTimeout() {
		lastProxyOperationTime = JavaSystem.NanoTime();
	}

	/// <summary>Sets the "done" flag.</summary>
	/// <param name="success">whether the connector terminated successfully.</param>
	/// <param name="lastData">
	/// if <c>success == true</c>, a buffer that may contain the
	///            remaining data received (can be <c>null</c> if no further
	///            data was received)
	/// </param>
	/// <exception cref="System.Exception">if starting ssh fails</exception>
	protected internal virtual void SetDone(bool success, Buffer lastData) {
		List<Callable<object>> buffered;
		Runnable unset = unregister.GetAndSet(null);
		if (unset != null) {
			unset.Run();
		}
		lock (@lock) {
			done = true;
			buffered = bufferedCommands;
			bufferedCommands = null;
		}
		if (success) {
			if (lastData != null && lastData.Available() > 0) {
				lastData.Compact();
				trailingDataHandler.Consume(lastData);
			}
			if (buffered != null) {
				foreach (Callable<object> starter in buffered) {
					starter.Call();
				}
			}
		}
	}

	public virtual void RunWhenDone(Callable<object> starter) {
		lock (@lock) {
			if (!done) {
				bufferedCommands.Add(starter);
				return;
			}
		}
		starter.Call();
	}

	/// <summary>Clears the proxy password.</summary>
	protected internal virtual void ClearPassword() {
		Arrays.Fill(proxyPassword, '\u0000');
		proxyPassword = new char[0];
	}

	public abstract void MessageReceived(IIoSession a0, IReadable a1);

	public abstract void SendClientProxyMetadata(IClientSession a0);
}
