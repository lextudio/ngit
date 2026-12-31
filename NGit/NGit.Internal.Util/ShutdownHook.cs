/*
 * Copyright (C) 2023, SAP SE and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Util;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// The singleton <see cref="ShutdownHook"/> provides a means to register
/// <see cref="ShutdownHook.IListener"/>s that are run when JGit is uninstalled, either
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>in an OSGi framework when this bundle is deactivated, or</description></item>
/// <item><description>otherwise, when the JVM as a whole shuts down.</description></item>
/// </list>
/// </remarks>
public class ShutdownHook : Sharpen.Enum {
	/// <summary>Singleton</summary>
	[Sharpen.JavaName("INSTANCE")] public static readonly ShutdownHook Instance = (ShutdownHook)new ShutdownHook().Init("INSTANCE", 0);

	private static readonly ShutdownHook[] values_ = { Instance };

	public static ShutdownHook[] Values() {
		return (ShutdownHook[])values_.Clone();
	}

	public static ShutdownHook ValueOf(string name) {
		return (ShutdownHook)Sharpen.Enum.ValueOf(typeof(ShutdownHook), name);
	}

	/// <summary>Object that needs to cleanup on shutdown.</summary>
	[Sharpen.JavaName("Listener")]
	public interface IListener {
		/// <summary>Cleanup resources when JGit is shut down.</summary>
		/// <remarks>
		/// <para>
		/// Implementations should be coded defensively
		/// </para><list type="bullet">
		/// <item><description>they should finish their work quickly
		/// </description></item><item><description>they should be written to be thread-safe and to avoid deadlocks
		/// insofar as possible
		/// </description></item><item><description>they should not rely blindly upon services that may have
		/// registered their own shutdown hooks and therefore may themselves be
		/// in the process of shutting down
		/// </description></item><item><description>attempts to use other thread-based services may lead to
		/// deadlocks.
		/// </description></item></list>
		/// See <c>Runtime.addShutdownHook</c> for more details.
		/// </remarks>
		void OnShutdown();

		/// <summary>A listener that calls what it is given.</summary>
		public sealed class Handlers : ShutdownHook.IListener {
			public System.Action WhenShutdown { get; set; }
			public void OnShutdown() => WhenShutdown?.Invoke();
		}
	}

	public sealed class ListenerLambda(System.Action body) : IListener {
		public void OnShutdown() {
			body();
		}
	}

	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(ShutdownHook));

	private readonly Set<ShutdownHook.IListener> listeners = ConcurrentHashMap.NewKeySet<ShutdownHook.IListener>();

	private readonly AtomicBoolean shutdownInProgress = new AtomicBoolean();

	internal ShutdownHook() {
		CleanupService.GetInstance().Register(new RunnableLambda(() => this.Cleanup()));
	}

	private void Cleanup() {
		if (!shutdownInProgress.GetAndSet(true)) {
			ExecutorService runner = Executors.NewWorkStealingPool();
			try {
				runner.Submit<object>(new CallableLambda<object>(() => {
					this.DoCleanup();
					return null;
				})).Get(30L, TimeUnit.SECONDS);
			}
			catch (System.Threading.ThreadInterruptedException e) {
				throw new Sharpen.RuntimeException(e.Message, e);
			}
			catch (ExecutionException e) {
				throw new Sharpen.RuntimeException(e.Message, e);
			}
			catch (TimeoutException e) {
				throw new Sharpen.RuntimeException(e.Message, e);
			}
			finally {
				runner.ShutdownNow();
			}
		}
	}

	private void DoCleanup() {
		listeners.ParallelStream().ForEach(new ConsumerLambda<ShutdownHook.IListener>((a0_) => this.Notify(a0_)));
	}

	private void Notify(ShutdownHook.IListener l) {
		Log.Debug(JGitText.Get().shutdownCleanup, l);
		try {
			l.OnShutdown();
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
			Log.Error(MessageFormat.Format(JGitText.Get().shutdownCleanupListenerFailed, l), e);
		}
	}

	/// <summary>
	/// Register object that needs cleanup during JGit shutdown if it is not
	/// already registered. Registration is disabled when JGit shutdown is
	/// already in progress.
	/// </summary>
	/// <param name="l">
	/// the object to call <see cref="ShutdownHook.IListener.OnShutdown"/> on when JGit
	///            shuts down
	/// </param>
	/// <returns><c>true</c> if this object has been registered</returns>
	public virtual bool Register(ShutdownHook.IListener l) {
		if (shutdownInProgress.Get()) {
			return listeners.Contains(l);
		}
		Log.Debug("register {} with shutdown hook", l);
		//$NON-NLS-1$
		listeners.Add(l);
		return true;
	}

	/// <summary>
	/// Unregister object that no longer needs cleanup during JGit shutdown if it
	/// is still registered. Unregistration is disabled when JGit shutdown is
	/// already in progress.
	/// </summary>
	/// <param name="l">
	/// the object registered to be notified for cleanup when the JVM
	///            shuts down
	/// </param>
	/// <returns><c>true</c> if this object is no longer registered</returns>
	public virtual bool Unregister(ShutdownHook.IListener l) {
		if (shutdownInProgress.Get()) {
			return !listeners.Contains(l);
		}
		Log.Debug("unregister {} from shutdown hook", l);
		//$NON-NLS-1$
		listeners.Remove(l);
		return true;
	}

	/// <summary>Whether a JGit shutdown is in progress</summary>
	/// <value><c>true</c> if a JGit shutdown is in progress</value>
	public virtual bool IsShutdownInProgress => shutdownInProgress.Get();
}
