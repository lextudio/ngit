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

/// <summary>Configuration for server-side signed push verification.</summary>
public class SignedPushConfig {
	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	[Sharpen.JavaName("KEY")] public static readonly Config.SectionParser<SignedPushConfig> Key = new Config.SectionParserLambda<SignedPushConfig>((a0_) => new SignedPushConfig(a0_));

	private string certNonceSeed;

	private int certNonceSlopLimit;

	private global::NGit.Transport.NonceGenerator nonceGenerator;

	/// <summary>Create a new config with default values disabling push verification.</summary>
	public SignedPushConfig() {
	}

	internal SignedPushConfig(Config cfg) {
		CertNonceSeed = cfg.GetString("receive", null, "certnonceseed");
		//$NON-NLS-1$ //$NON-NLS-2$
		certNonceSlopLimit = cfg.GetInt("receive", "certnonceslop", 0);
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	/// <summary>Get the configured seed.</summary>
	/// <value>the configured seed.</value>
	public virtual string CertNonceSeed {
		get {
			return certNonceSeed;
		}
		set {
			certNonceSeed = value;
		}
	}

	/// <summary>Get the configured nonce slop limit.</summary>
	/// <value>the configured nonce slop limit.</value>
	public virtual int CertNonceSlopLimit {
		get {
			return certNonceSlopLimit;
		}
		set {
			certNonceSlopLimit = value;
		}
	}

	/// <summary>
	/// Get the <see cref="global::NGit.Transport.NonceGenerator"/> used for signed
	/// pushes.
	/// </summary>
	/// <value>the configured nonce generator.</value>
	/// <remarks>
	/// If <see cref="SignedPushConfig.NonceGenerator"/> was used to set a non-null
	/// implementation, that will be returned. If no custom implementation was
	/// set but <see cref="SignedPushConfig.CertNonceSeed"/> was called, returns a
	/// newly-created <see cref="HMACSHA1NonceGenerator"/>.
	/// </remarks>
	public virtual global::NGit.Transport.NonceGenerator NonceGenerator {
		get {
			if (nonceGenerator != null) {
				return nonceGenerator;
			}
			else if (certNonceSeed != null) {
				return new HMACSHA1NonceGenerator(certNonceSeed);
			}
			return null;
		}
		set {
			nonceGenerator = value;
		}
	}
}
