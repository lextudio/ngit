/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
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
 * A class that is registered as an OSGi service via the manifest. If JGit runs
 * in OSGi, OSGi will instantiate a singleton as soon as the bundle is activated
 * since this class is an immediate OSGi component with no dependencies. OSGi
 * will then call its {@link #start()} method. If JGit is not running in OSGi,
 * {@link #getInstance()} will lazily create an instance.
 * <p>
 * An OSGi-created {@link CleanupService} will run the registered cleanup when
 * the {@code org.eclipse.jgit} bundle is deactivated. A lazily created instance
 * will register the cleanup as a JVM shutdown hook.
 * </p>
 */
public sealed class CleanupService {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(CleanupService));

	private static readonly object LOCK = new object();

	private static CleanupService INSTANCE;

	private readonly bool isOsgi;

	private JGitText jgitText;

	private Runnable cleanup;

	/*
	 * Public component constructor for OSGi DS. Do <em>not</em> call this
	 * explicitly! (Unfortunately this constructor must be public because of
	 * OSGi requirements.)
	 */
	public CleanupService() {
		this.isOsgi = true;
		SetInstance(this);
	}

	private CleanupService(bool isOsgi) {
		this.isOsgi = isOsgi;
	}

	private static void SetInstance(CleanupService service) {
		lock (LOCK) {
			INSTANCE = service;
		}
	}

	/*
	 * Obtains the singleton instance of the {@link CleanupService} that knows
	 * whether or not it is running on OSGi.
	 *
	 * @return the {@link CleanupService} singleton instance
	 */
	public static CleanupService GetInstance() {
		lock (LOCK) {
			if (INSTANCE == null) {
				INSTANCE = new CleanupService(false);
			}
			return INSTANCE;
		}
	}

	internal void Start() {
		// Nothing to do
	}

	internal void Register(Runnable cleanUp) {
		if (isOsgi) {
			cleanup = cleanUp;
		}
		else {
			// Ensure the JGitText class is loaded. Depending on the framework
			// JGit runs in, it may not be possible anymore to load classes when
			// the hook runs. For instance when run in a maven plug-in: the
			// Plexus class world that loaded JGit may already have been
			// disposed by the time the JVM shutdown hook runs when the whole
			// maven build terminates.
			jgitText = JGitText.Get();
			System.Diagnostics.Debug.Assert(jgitText != null);
			try {
				Runtime.GetRuntime().AddShutdownHook(new Thread(new RunnableLambda(() => {
					try {
						cleanUp.Run();
						// Don't catch exceptions; let the JVM do the problem
						// reporting.
					}
					finally {
						jgitText = null;
					}
				})));
			}
			catch (System.InvalidOperationException e) {
				// Ignore -- the JVM is already shutting down.
			}
		}
	}

	internal void ShutDown() {
		if (isOsgi && cleanup != null) {
			Runnable r = cleanup;
			cleanup = null;
			try {
				r.Run();
			}
			catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
				LOG.Error(JGitText.Get().shutdownCleanupFailed, e);
			}
		}
	}
}
