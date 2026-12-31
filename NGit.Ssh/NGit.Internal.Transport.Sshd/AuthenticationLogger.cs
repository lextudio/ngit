/*
 * Copyright (C) 2022 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using IClientSession = SshdSharp.Client.Session.IClientSession;
using IPasswordAuthenticationReporter = SshdSharp.Client.Auth.Password.IPasswordAuthenticationReporter;
using IPublicKeyAuthenticationReporter = SshdSharp.Client.Auth.Pubkey.IPublicKeyAuthenticationReporter;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using UserAuthPassword = SshdSharp.Client.Auth.Password.UserAuthPassword;
using UserAuthPublicKey = SshdSharp.Client.Auth.Pubkey.UserAuthPublicKey;

/// <summary>Provides a log of authentication attempts for a <see cref="IClientSession"/>.</summary>
public class AuthenticationLogger {
	private readonly List<string> messages = new ArrayList<string>();

	internal sealed class PublicKeyAuthenticationReporter_1 : IPublicKeyAuthenticationReporter {
		internal PublicKeyAuthenticationReporter_1(AuthenticationLogger outer_) {
			this.outer_ = outer_;
		}

		internal bool hasAttempts;

		public void SignalAuthenticationAttempt(IClientSession session, string service, KeyPair identity, string signature) {
			hasAttempts = true;
			string message;
			if (identity.GetPrivate() == null) {
				// SSH agent key
				message = MessageFormat.Format(SshdText.Get().authPubkeyAttemptAgent, UserAuthPublicKey.NAME, KeyUtils.GetKeyType(identity), CachingKeyPairProvider.GetKeyId(session, identity), signature);
			}
			else {
				message = MessageFormat.Format(SshdText.Get().authPubkeyAttempt, UserAuthPublicKey.NAME, KeyUtils.GetKeyType(identity), CachingKeyPairProvider.GetKeyId(session, identity), signature);
			}
			outer_.messages.Add(message);
		}

		public void SignalAuthenticationExhausted(IClientSession session, string service) {
			string message;
			if (hasAttempts) {
				message = MessageFormat.Format(SshdText.Get().authPubkeyExhausted, UserAuthPublicKey.NAME);
			}
			else {
				message = MessageFormat.Format(SshdText.Get().authPubkeyNoKeys, UserAuthPublicKey.NAME);
			}
			outer_.messages.Add(message);
			hasAttempts = false;
		}

		public void SignalAuthenticationFailure(IClientSession session, string service, KeyPair identity, bool partial, List<string> serverMethods) {
			string message;
			if (partial) {
				message = MessageFormat.Format(SshdText.Get().authPubkeyPartialSuccess, UserAuthPublicKey.NAME, KeyUtils.GetKeyType(identity), CachingKeyPairProvider.GetKeyId(session, identity), serverMethods);
			}
			else {
				message = MessageFormat.Format(SshdText.Get().authPubkeyFailure, UserAuthPublicKey.NAME, KeyUtils.GetKeyType(identity), CachingKeyPairProvider.GetKeyId(session, identity));
			}
			outer_.messages.Add(message);
		}

		internal readonly AuthenticationLogger outer_;
	}

	// We're interested in this log only in the failure case, so we don't need
	// to log authentication success.
	private IPublicKeyAuthenticationReporter pubkeyLogger;

	internal sealed class PasswordAuthenticationReporter_2 : IPasswordAuthenticationReporter {
		internal PasswordAuthenticationReporter_2(AuthenticationLogger outer_) {
			this.outer_ = outer_;
		}

		internal int attempts;

		public void SignalAuthenticationAttempt(IClientSession session, string service, string oldPassword, bool modified, string newPassword) {
			attempts++;
			string message;
			if (modified) {
				message = MessageFormat.Format(SshdText.Get().authPasswordChangeAttempt, UserAuthPassword.NAME, Integer.ValueOf(attempts));
			}
			else {
				message = MessageFormat.Format(SshdText.Get().authPasswordAttempt, UserAuthPassword.NAME, Integer.ValueOf(attempts));
			}
			outer_.messages.Add(message);
		}

		public void SignalAuthenticationExhausted(IClientSession session, string service) {
			string message;
			if (attempts > 0) {
				message = MessageFormat.Format(SshdText.Get().authPasswordExhausted, UserAuthPassword.NAME);
			}
			else {
				message = MessageFormat.Format(SshdText.Get().authPasswordNotTried, UserAuthPassword.NAME);
			}
			outer_.messages.Add(message);
			attempts = 0;
		}

		public void SignalAuthenticationFailure(IClientSession session, string service, string password, bool partial, List<string> serverMethods) {
			string message;
			if (partial) {
				message = MessageFormat.Format(SshdText.Get().authPasswordPartialSuccess, UserAuthPassword.NAME, serverMethods);
			}
			else {
				message = MessageFormat.Format(SshdText.Get().authPasswordFailure, UserAuthPassword.NAME);
			}
			outer_.messages.Add(message);
		}

		internal readonly AuthenticationLogger outer_;
	}

	private IPasswordAuthenticationReporter passwordLogger;

	/// <summary>
	/// Creates a new <see cref="AuthenticationLogger"/> and configures the
	/// <see cref="IClientSession"/> to report authentication attempts through this
	/// instance.
	/// </summary>
	/// <param name="session">to configure</param>
	public AuthenticationLogger(IClientSession session) {
		Init_();
		session.PublicKeyAuthenticationReporter = pubkeyLogger;
		session.PasswordAuthenticationReporter = passwordLogger;
		// TODO: keyboard-interactive? sshd 2.8.0 has no callback
		// interface for it.
	}

	/// <summary>Retrieves the log messages for the authentication attempts.</summary>
	/// <value>the messages as an unmodifiable list</value>
	public virtual List<string> Log => Collections.UnmodifiableList<string>(messages);

	/// <summary>Drops all previously recorded log messages.</summary>
	public virtual void Clear() {
		messages.Clear();
	}

	private void Init_() {
		pubkeyLogger = new PublicKeyAuthenticationReporter_1(this);
		passwordLogger = new PasswordAuthenticationReporter_2(this);
	}
}
