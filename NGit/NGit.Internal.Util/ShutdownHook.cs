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

/*
 * The singleton {@link ShutdownHook} provides a means to register
 * {@link Listener}s that are run when JGit is uninstalled, either
 * <ul>
 * <li>in an OSGi framework when this bundle is deactivated, or</li>
 * <li>otherwise, when the JVM as a whole shuts down.</li>
 * </ul>
 */
public class ShutdownHook : Sharpen.Enum {
	/*
	 * Singleton
	 */
	public static readonly ShutdownHook INSTANCE = (ShutdownHook)new ShutdownHook().Init("INSTANCE", 0);

	private static readonly ShutdownHook[] values_ = { INSTANCE };

	public static ShutdownHook[] Values() {
		return (ShutdownHook[])values_.Clone();
	}

	public static ShutdownHook ValueOf(string name) {
		return (ShutdownHook)Sharpen.Enum.ValueOf(typeof(ShutdownHook), name);
	}

	/*
	 * Object that needs to cleanup on shutdown.
	 */
	public interface Listener {
		/*
		 * Cleanup resources when JGit is shut down.
		 * <p>
		 * Implementations should be coded defensively
		 * <ul>
		 * <li>they should finish their work quickly
		 * <li>they should be written to be thread-safe and to avoid deadlocks
		 * insofar as possible
		 * <li>they should not rely blindly upon services that may have
		 * registered their own shutdown hooks and therefore may themselves be
		 * in the process of shutting down
		 * <li>attempts to use other thread-based services may lead to
		 * deadlocks.
		 * </ul>
		 * See {@link Runtime#addShutdownHook} for more details.
		 */
		void OnShutdown();
	}

	public sealed class ListenerLambda(System.Action body) : Listener {
		public void OnShutdown() {
			body();
		}
	}

	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(ShutdownHook));

	private readonly Set<ShutdownHook.Listener> listeners = ConcurrentHashMap.NewKeySet<ShutdownHook.Listener>();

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
		listeners.ParallelStream().ForEach(new ConsumerLambda<ShutdownHook.Listener>((a0_) => this.Notify(a0_)));
	}

	private void Notify(ShutdownHook.Listener l) {
		LOG.Debug(JGitText.Get().shutdownCleanup, l);
		try {
			l.OnShutdown();
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
			LOG.Error(MessageFormat.Format(JGitText.Get().shutdownCleanupListenerFailed, l), e);
		}
	}

	/*
	 * Register object that needs cleanup during JGit shutdown if it is not
	 * already registered. Registration is disabled when JGit shutdown is
	 * already in progress.
	 *
	 * @param l
	 *            the object to call {@link Listener#onShutdown} on when JGit
	 *            shuts down
	 * @return {@code true} if this object has been registered
	 */
	public virtual bool Register(ShutdownHook.Listener l) {
		if (shutdownInProgress.Get()) {
			return listeners.Contains(l);
		}
		LOG.Debug("register {} with shutdown hook", l);
		//$NON-NLS-1$
		listeners.Add(l);
		return true;
	}

	/*
	 * Unregister object that no longer needs cleanup during JGit shutdown if it
	 * is still registered. Unregistration is disabled when JGit shutdown is
	 * already in progress.
	 *
	 * @param l
	 *            the object registered to be notified for cleanup when the JVM
	 *            shuts down
	 * @return {@code true} if this object is no longer registered
	 */
	public virtual bool Unregister(ShutdownHook.Listener l) {
		if (shutdownInProgress.Get()) {
			return !listeners.Contains(l);
		}
		LOG.Debug("unregister {} from shutdown hook", l);
		//$NON-NLS-1$
		listeners.Remove(l);
		return true;
	}

	/*
	 * Whether a JGit shutdown is in progress
	 *
	 * @return {@code true} if a JGit shutdown is in progress
	 */
	public virtual bool IsShutdownInProgress() {
		return shutdownInProgress.Get();
	}
}
