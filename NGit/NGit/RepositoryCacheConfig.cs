/*
 * Copyright (C) 2016 Ericsson and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>Configuration parameters for JVM-wide repository cache used by JGit.</summary>
public class RepositoryCacheConfig {
	/// <summary>
	/// Set cleanupDelayMillis to this value in order to switch off time-based
	/// cache eviction. Expired cache entries will only be evicted when
	/// RepositoryCache.clearExpired or RepositoryCache.clear are called.
	/// </summary>
	[Sharpen.JavaName("NO_CLEANUP")] public const long NoCleanup = 0;

	/// <summary>
	/// Set cleanupDelayMillis to this value in order to auto-set it to minimum
	/// of 1/10 of expireAfterMillis and 10 minutes
	/// </summary>
	[Sharpen.JavaName("AUTO_CLEANUP_DELAY")] public const long AutoCleanupDelay = -1;

	private long expireAfterMillis;

	private long cleanupDelayMillis;

	/// <summary>Create a default configuration.</summary>
	public RepositoryCacheConfig() {
		expireAfterMillis = TimeUnit.HOURS.ToMillis(1);
		cleanupDelayMillis = AutoCleanupDelay;
	}

	/// <summary>
	/// Get the time an unused repository should be expired and be evicted from
	/// the RepositoryCache in milliseconds.
	/// </summary>
	/// <value>
	/// the time an unused repository should be expired and be evicted
	///         from the RepositoryCache in milliseconds. Default is 1
	///         hour.
	/// </value>
	public virtual long ExpireAfter {
		get {
			return expireAfterMillis;
		}
		set {
			this.expireAfterMillis = value;
		}
	}

	/// <summary>
	/// Get the delay between the periodic cleanup of expired repository in
	/// milliseconds.
	/// </summary>
	/// <value>
	/// the delay between the periodic cleanup of expired repository in
	///         milliseconds. Default is minimum of 1/10 of expireAfterMillis
	///         and 10 minutes
	/// </value>
	public virtual long CleanupDelay {
		get {
			if (cleanupDelayMillis < 0) {
				return JavaMath.Min(expireAfterMillis / 10, TimeUnit.MINUTES.ToMillis(10));
			}
			return cleanupDelayMillis;
		}
		set {
			this.cleanupDelayMillis = value;
		}
	}

	/// <summary>Update properties by setting fields from the configuration.</summary>
	/// <param name="config">configuration to read properties from.</param>
	/// <returns><c>this</c>.</returns>
	/// <remarks>
	/// If a property is not defined in the configuration, then it is left
	/// unmodified.
	/// </remarks>
	public virtual RepositoryCacheConfig FromConfig(Config config) {
		ExpireAfter = config.GetTimeUnit("core", null, "repositoryCacheExpireAfter", ExpireAfter, TimeUnit.MILLISECONDS);
		CleanupDelay = config.GetTimeUnit("core", null, "repositoryCacheCleanupDelay", AutoCleanupDelay, TimeUnit.MILLISECONDS);
		return this;
	}

	/// <summary>Install this configuration as the live settings.</summary>
	/// <remarks>The new configuration is applied immediately.</remarks>
	public virtual void Install() {
		RepositoryCache.Reconfigure(this);
	}
}
