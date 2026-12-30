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

/*
 * A {@link KeyPasswordProvider} based on a {@link CredentialsProvider}.
 *
 * @since 5.2
 */
public class IdentityPasswordProvider : KeyPasswordProvider {
	private CredentialsProvider provider;

	/*
	 * The number of times to ask successively for a password for a given
	 * identity resource.
	 */
	private int attempts = 1;

	/*
	 * A simple state object for repeated attempts to get a password for a
	 * resource.
	 */
	protected internal class State {
		internal int count = 0;

		internal char[] password;

		/*
		 * Obtains the current count. The initial count is zero.
		 *
		 * @return the count
		 */
		public virtual int GetCount() {
			return count;
		}

		/*
		 * Increments the current count. Should be called for each new attempt
		 * to get a password.
		 *
		 * @return the incremented count.
		 */
		public virtual int IncCount() {
			return ++count;
		}

		/*
		 * Remembers the password.
		 *
		 * @param password
		 *            the password
		 */
		public virtual void SetPassword(char[] password) {
			if (this.password != null) {
				Arrays.Fill(this.password, '\u0000');
			}
			if (password != null) {
				this.password = ((char[])password.Clone());
			}
			else {
				this.password = null;
			}
		}

		/*
		 * Retrieves the password from the current attempt.
		 *
		 * @return the password, or {@code null} if none was obtained
		 */
		public virtual char[] GetPassword() {
			return password;
		}
	}

	/*
	 * Counts per resource key.
	 */
	private readonly Map<URIish, IdentityPasswordProvider.State> current = new HashMap<URIish, IdentityPasswordProvider.State>();

	/*
	 * Creates a new {@link IdentityPasswordProvider} to get the passphrase for
	 * an encrypted identity.
	 *
	 * @param provider
	 *            to use
	 */
	public IdentityPasswordProvider(CredentialsProvider provider) {
		this.provider = provider;
	}

	public virtual void SetAttempts(int numberOfPasswordPrompts) {
		if (numberOfPasswordPrompts <= 0) {
			throw new System.ArgumentException("Number of password prompts must be >= 1");
			//$NON-NLS-1$
		}
		attempts = numberOfPasswordPrompts;
	}

	public virtual int GetAttempts() {
		return JavaMath.Max(1, attempts);
	}

	public virtual char[] GetPassphrase(URIish uri, int attempt) {
		return GetPassword(uri, attempt, current.ComputeIfAbsent(uri, new FunctionLambda<URIish, IdentityPasswordProvider.State>((_) => new IdentityPasswordProvider.State())));
	}

	/*
	 * Retrieves a password to decrypt a private key.
	 *
	 * @param uri
	 *            identifying the resource to obtain a password for
	 * @param attempt
	 *            number of previous attempts to get a passphrase
	 * @param state
	 *            encapsulating state information about attempts to get the
	 *            password
	 * @return the password, or {@code null} or the empty string if none
	 *         available.
	 * @throws IOException
	 *             if an error occurs
	 */
	protected internal virtual char[] GetPassword(URIish uri, int attempt, IdentityPasswordProvider.State state) {
		state.SetPassword(null);
		state.IncCount();
		string message = state.count == 1 ? SshdText.Get().keyEncryptedMsg : SshdText.Get().keyEncryptedRetry;
		char[] pass = GetPassword(uri, MessageFormat.Format(message, uri));
		state.SetPassword(pass);
		return pass;
	}

	/*
	 * Retrieves the JGit {@link CredentialsProvider} to use for user
	 * interaction.
	 *
	 * @return the {@link CredentialsProvider} or {@code null} if none
	 *         configured
	 * @since 5.10
	 */
	protected internal virtual CredentialsProvider GetCredentialsProvider() {
		return provider;
	}

	/*
	 * Obtains the passphrase/password for an encrypted private key via the
	 * {@link #getCredentialsProvider() configured CredentialsProvider}.
	 *
	 * @param uri
	 *            identifying the resource to obtain a password for
	 * @param message
	 *            optional message text to display; may be {@code null} or empty
	 *            if none
	 * @return the password entered, or {@code null} if no
	 *         {@link CredentialsProvider} is configured or none was entered
	 * @throws java.util.concurrent.CancellationException
	 *             if the user canceled the operation
	 * @since 5.10
	 */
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
			char[] pass = password.GetValue();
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

	/*
	 * Cancels the authentication process. Called by
	 * {@link #getPassword(URIish, String)} when the user interaction has been
	 * canceled. If this throws a
	 * {@link java.util.concurrent.CancellationException}, the authentication
	 * process is aborted; otherwise it may continue with the next configured
	 * authentication mechanism, if any.
	 * <p>
	 * This default implementation always throws a
	 * {@link java.util.concurrent.CancellationException}.
	 * </p>
	 *
	 * @throws java.util.concurrent.CancellationException
	 *             always
	 * @since 5.10
	 */
	protected internal virtual void CancelAuthentication() {
		throw new AuthenticationCanceledException();
	}

	/*
	 * Invoked to inform the password provider about the decoding result.
	 *
	 * @param uri
	 *            identifying the key resource the key was attempted to be
	 *            loaded from
	 * @param state
	 *            associated with this key
	 * @param password
	 *            the password that was attempted
	 * @param err
	 *            the attempt result - {@code null} for success
	 * @return how to proceed in case of error
	 * @throws IOException
	 *             if an IO error occurred
	 * @throws GeneralSecurityException
	 *             something went wrong
	 */
	protected internal virtual bool KeyLoaded(URIish uri, IdentityPasswordProvider.State state, char[] password, System.Exception err) {
		if (err == null || password == null) {
			// Success, or an error before we even asked for a password (could
			// also be a non-encrypted key, or a user cancellation): don't
			// retry.
			return false;
		}
		if (state != null && state.GetCount() < attempts) {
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
			retry = KeyLoaded(uri, state, state == null ? null : state.GetPassword(), error);
		}
		finally {
			if (state != null) {
				state.SetPassword(null);
			}
			if (!retry) {
				current.Remove(uri);
			}
		}
		return retry;
	}
}
