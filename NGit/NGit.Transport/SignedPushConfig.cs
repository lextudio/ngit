/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Config = NGit.Config;

/*
 * Configuration for server-side signed push verification.
 *
 * @since 4.1
 */
public class SignedPushConfig {
	/* Key for {@link Config#get(SectionParser)}. */
	public static readonly Config.SectionParser<SignedPushConfig> KEY = new Config.SectionParserLambda<SignedPushConfig>((a0_) => new SignedPushConfig(a0_));

	private string certNonceSeed;

	private int certNonceSlopLimit;

	private NonceGenerator nonceGenerator;

	/*
	 * Create a new config with default values disabling push verification.
	 */
	public SignedPushConfig() {
	}

	internal SignedPushConfig(Config cfg) {
		SetCertNonceSeed(cfg.GetString("receive", null, "certnonceseed"));
		//$NON-NLS-1$ //$NON-NLS-2$
		certNonceSlopLimit = cfg.GetInt("receive", "certnonceslop", 0);
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	/*
	 * Set the seed used by the nonce verifier.
	 * <p>
	 * Setting this to a non-null value enables push certificate verification
	 * using the default
	 * {@link org.eclipse.jgit.transport.HMACSHA1NonceGenerator} implementation,
	 * if a different implementation was not set using
	 * {@link #setNonceGenerator(NonceGenerator)}.
	 *
	 * @param seed
	 *            new seed value.
	 */
	public virtual void SetCertNonceSeed(string seed) {
		certNonceSeed = seed;
	}

	/*
	 * Get the configured seed.
	 *
	 * @return the configured seed.
	 */
	public virtual string GetCertNonceSeed() {
		return certNonceSeed;
	}

	/*
	 * Set the nonce slop limit.
	 * <p>
	 * Old but valid nonces within this limit will be accepted.
	 *
	 * @param limit
	 *            new limit in seconds.
	 */
	public virtual void SetCertNonceSlopLimit(int limit) {
		certNonceSlopLimit = limit;
	}

	/*
	 * Get the configured nonce slop limit.
	 *
	 * @return the configured nonce slop limit.
	 */
	public virtual int GetCertNonceSlopLimit() {
		return certNonceSlopLimit;
	}

	/*
	 * Set the {@link org.eclipse.jgit.transport.NonceGenerator} used for signed
	 * pushes.
	 * <p>
	 * Setting this to a non-null value enables push certificate verification.
	 * If this method is called, this implementation will be used instead of the
	 * default {@link org.eclipse.jgit.transport.HMACSHA1NonceGenerator} even if
	 * {@link #setCertNonceSeed(String)} was called.
	 *
	 * @param generator
	 *            new nonce generator.
	 */
	public virtual void SetNonceGenerator(NonceGenerator generator) {
		nonceGenerator = generator;
	}

	/*
	 * Get the {@link org.eclipse.jgit.transport.NonceGenerator} used for signed
	 * pushes.
	 * <p>
	 * If {@link #setNonceGenerator(NonceGenerator)} was used to set a non-null
	 * implementation, that will be returned. If no custom implementation was
	 * set but {@link #setCertNonceSeed(String)} was called, returns a
	 * newly-created {@link org.eclipse.jgit.transport.HMACSHA1NonceGenerator}.
	 *
	 * @return the configured nonce generator.
	 */
	public virtual NonceGenerator GetNonceGenerator() {
		if (nonceGenerator != null) {
			return nonceGenerator;
		}
		else if (certNonceSeed != null) {
			return new HMACSHA1NonceGenerator(certNonceSeed);
		}
		return null;
	}
}
