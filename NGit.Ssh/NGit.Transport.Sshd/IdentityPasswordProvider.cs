/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;
using AuthenticationCanceledException = NGit.Internal.Transport.Sshd.AuthenticationCanceledException;
using CredentialItem = NGit.Transport.CredentialItem;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;
using StringUtils = NGit.Util.StringUtils;
using URIish = NGit.Transport.URIish;

/// <summary>A <see cref="IKeyPasswordProvider"/> based on a <see cref="CredentialsProvider"/>.</summary>
public class IdentityPasswordProvider : IKeyPasswordProvider {
	private global::NGit.Transport.CredentialsProvider provider;

	/// <summary>
	/// The number of times to ask successively for a password for a given
	/// identity resource.
	/// </summary>
	private int attempts = 1;

	/// <summary>
	/// A simple state object for repeated attempts to get a password for a
	/// resource.
	/// </summary>
	protected internal class State {
		internal int count = 0;

		internal char[] password;

		/// <summary>Obtains the current count. The initial count is zero.</summary>
		/// <value>the count</value>
		public virtual int Count => count;

		/// <summary>
		/// Increments the current count. Should be called for each new attempt
		/// to get a password.
		/// </summary>
		/// <returns>the incremented count.</returns>
		public virtual int IncCount() {
			return ++count;
		}

		/// <summary>Retrieves the password from the current attempt.</summary>
		/// <value>the password, or <c>null</c> if none was obtained</value>
		public virtual char[] Password {
			get {
				return password;
			}
			set {
				if (this.password != null) {
					Arrays.Fill(this.password, '\u0000');
				}
				if (value != null) {
					this.password = ((char[])value.Clone());
				}
				else {
					this.password = null;
				}
			}
		}
	}

	/// <summary>Counts per resource key.</summary>
	private readonly Map<URIish, IdentityPasswordProvider.State> current = new HashMap<URIish, IdentityPasswordProvider.State>();

	/// <summary>
	/// Creates a new <see cref="IdentityPasswordProvider"/> to get the passphrase for
	/// an encrypted identity.
	/// </summary>
	/// <param name="provider">to use</param>
	public IdentityPasswordProvider(global::NGit.Transport.CredentialsProvider provider) {
		this.provider = provider;
	}

	public virtual void SetAttempts(int numberOfPasswordPrompts) {
		if (numberOfPasswordPrompts <= 0) {
			throw new System.ArgumentException("Number of password prompts must be >= 1");
			//$NON-NLS-1$
		}
		attempts = numberOfPasswordPrompts;
	}

	public virtual int Attempts => JavaMath.Max(1, attempts);

	public virtual char[] GetPassphrase(URIish uri, int attempt) {
		return GetPassword(uri, attempt, current.ComputeIfAbsent(uri, new FunctionLambda<URIish, IdentityPasswordProvider.State>((_) => new IdentityPasswordProvider.State())));
	}

	/// <summary>Retrieves a password to decrypt a private key.</summary>
	/// <param name="uri">identifying the resource to obtain a password for</param>
	/// <param name="attempt">number of previous attempts to get a passphrase</param>
	/// <param name="state">
	/// encapsulating state information about attempts to get the
	///            password
	/// </param>
	/// <returns>
	/// the password, or <c>null</c> or the empty string if none
	///         available.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an error occurs</exception>
	protected internal virtual char[] GetPassword(URIish uri, int attempt, IdentityPasswordProvider.State state) {
		state.Password = null;
		state.IncCount();
		string message = state.count == 1 ? SshdText.Get().keyEncryptedMsg : SshdText.Get().keyEncryptedRetry;
		char[] pass = GetPassword(uri, MessageFormat.Format(message, uri));
		state.Password = pass;
		return pass;
	}

	/// <summary>
	/// Retrieves the JGit <see cref="global::NGit.Transport.CredentialsProvider"/> to use for user
	/// interaction.
	/// </summary>
	/// <value>
	/// the <see cref="global::NGit.Transport.CredentialsProvider"/> or <c>null</c> if none
	///         configured
	/// </value>
	protected internal virtual global::NGit.Transport.CredentialsProvider CredentialsProvider => provider;

	/// <summary>
	/// Obtains the passphrase/password for an encrypted private key via the
	/// <see cref="IdentityPasswordProvider.CredentialsProvider">configured CredentialsProvider</see>.
	/// </summary>
	/// <param name="uri">identifying the resource to obtain a password for</param>
	/// <param name="message">
	/// optional message text to display; may be <c>null</c> or empty
	///            if none
	/// </param>
	/// <returns>
	/// the password entered, or <c>null</c> if no
	///         <see cref="global::NGit.Transport.CredentialsProvider"/> is configured or none was entered
	/// </returns>
	/// <remarks>Throws <c>java.util.concurrent.CancellationException</c> if the user canceled the operation</remarks>
	protected internal virtual char[] GetPassword(URIish uri, string message) {
		if (provider == null) {
			return null;
		}
		bool haveMessage = !StringUtils.IsEmptyOrNull(message);
		List<CredentialItem> items = new ArrayList<CredentialItem>(haveMessage ? 2 : 1);
		if (haveMessage) {
			items.Add(new CredentialItem.InformationalMessage(message));
		}
		CredentialItem.Password password = new CredentialItem.Password(SshdText.Get().keyEncryptedPrompt);
		items.Add(password);
		try {
			bool completed = provider.Get(uri, items);
			char[] pass = password.Value;
			if (!completed) {
				CancelAuthentication();
				return null;
			}
			return pass == null ? null : ((char[])pass.Clone());
		}
		finally {
			password.Clear();
		}
	}

	/// <summary>
	/// Cancels the authentication process. Called by
	/// <see cref="IdentityPasswordProvider.GetPassword"/> when the user interaction has been
	/// canceled. If this throws a
	/// <c>java.util.concurrent.CancellationException</c>, the authentication
	/// process is aborted; otherwise it may continue with the next configured
	/// authentication mechanism, if any.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This default implementation always throws a
	/// <c>java.util.concurrent.CancellationException</c>.
	/// </para><para>Throws <c>java.util.concurrent.CancellationException</c> always</para>
	/// </remarks>
	protected internal virtual void CancelAuthentication() {
		throw new AuthenticationCanceledException();
	}

	/// <summary>Invoked to inform the password provider about the decoding result.</summary>
	/// <param name="uri">
	/// identifying the key resource the key was attempted to be
	///            loaded from
	/// </param>
	/// <param name="state">associated with this key</param>
	/// <param name="password">the password that was attempted</param>
	/// <param name="err">the attempt result - <c>null</c> for success</param>
	/// <returns>how to proceed in case of error</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>Throws <c>GeneralSecurityException</c> something went wrong</remarks>
	protected internal virtual bool KeyLoaded(URIish uri, IdentityPasswordProvider.State state, char[] password, System.Exception err) {
		if (err == null || password == null) {
			// Success, or an error before we even asked for a password (could
			// also be a non-encrypted key, or a user cancellation): don't
			// retry.
			return false;
		}
		if (state != null && state.Count < attempts) {
			// We asked for a password, and have not yet exhausted the number of
			// attempts. Assume the password was incorrect.
			return true;
		}
		// Attempts exhausted
		if (err is GeneralSecurityException) {
			// Top-level exception with a better exception message. The
			// framework would otherwise re-throw 'err'.
			throw new InvalidKeyException(MessageFormat.Format(SshdText.Get().identityFileCannotDecrypt, uri), err);
		}
		// I/O error.
		return false;
	}

	public virtual bool KeyLoaded(URIish uri, int attempt, System.Exception error) {
		IdentityPasswordProvider.State state = null;
		bool retry = false;
		try {
			state = current.Get(uri);
			retry = KeyLoaded(uri, state, state == null ? null : state.Password, error);
		}
		finally {
			if (state != null) {
				state.Password = null;
			}
			if (!retry) {
				current.Remove(uri);
			}
		}
		return retry;
	}
}
