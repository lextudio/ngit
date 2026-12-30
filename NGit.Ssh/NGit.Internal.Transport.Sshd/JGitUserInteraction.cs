/*
 * Copyright (C) 2018, 2022 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using ClientSession = SshdSharp.Client.Session.ClientSession;
using CredentialItem = NGit.Transport.CredentialItem;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using Session = SshdSharp.Common.Session.Session;
using SessionListener = SshdSharp.Common.Session.SessionListener;
using SshConstants = NGit.Transport.SshConstants;
using URIish = NGit.Transport.URIish;
using UserInteraction = SshdSharp.Client.Auth.Keyboard.UserInteraction;

/*
 * A {@link UserInteraction} callback implementation based on a
 * {@link CredentialsProvider}.
 */
public class JGitUserInteraction : UserInteraction {
	private readonly CredentialsProvider provider;

	/*
	 * We need to reset the JGit credentials provider if we have repeated
	 * attempts.
	 */
	private readonly Map<Session, SessionListener> ongoing = new ConcurrentHashMap<Session, SessionListener>();

	/*
	 * Creates a new {@link JGitUserInteraction} for interactive password input
	 * based on the given {@link CredentialsProvider}.
	 *
	 * @param provider
	 *            to use
	 */
	public JGitUserInteraction(CredentialsProvider provider) {
		this.provider = provider;
	}

	public virtual bool IsInteractionAllowed(ClientSession session) {
		return provider != null && provider.IsInteractive();
	}

	public virtual string[] Interactive(ClientSession session, string name, string instruction, string lang, string[] prompt, bool[] echo) {
		// This is keyboard-interactive or password authentication
		List<CredentialItem> items = new ArrayList<CredentialItem>();
		int numberOfHiddenInputs = 0;
		for (int i = 0; i < prompt.Length; i++) {
			bool hidden = i < echo.Length && !echo[i];
			if (hidden) {
				numberOfHiddenInputs++;
			}
		}
		// RFC 4256 (SSH_MSG_USERAUTH_INFO_REQUEST) says: "The language tag is
		// deprecated and SHOULD be the empty string." and "[If there are no
		// prompts] the client SHOULD still display the name and instruction
		// fields" and "[The] client SHOULD print the name and instruction (if
		// non-empty)"
		if (name != null && !name.IsEmpty()) {
			items.Add(new CredentialItem.InformationalMessage(name));
		}
		if (instruction != null && !instruction.IsEmpty()) {
			items.Add(new CredentialItem.InformationalMessage(instruction));
		}
		for (int i = 0; i < prompt.Length; i++) {
			bool hidden = i < echo.Length && !echo[i];
			if (hidden && numberOfHiddenInputs == 1) {
				// We need to somehow trigger storing the password in the
				// Eclipse secure storage in EGit. Currently, this is done only
				// for password fields.
				items.Add(new CredentialItem.Password());
				// TODO Possibly change EGit to store all hidden strings
				// (keyed by the URI and the prompt?) so that we don't have to
				// use this kludge here.
			}
			else {
				items.Add(new CredentialItem.StringType(prompt[i], hidden));
			}
		}
		if (items.IsEmpty()) {
			// Huh? No info, no prompts?
			return prompt;
			// Is known to have length zero here
		}
		URIish uri = ToURI(session.GetUsername(), (InetSocketAddress)session.GetConnectAddress());
		// Reset the provider for this URI if it's not the first attempt and we
		// have hidden inputs. Otherwise add a session listener that will remove
		// itself once authenticated.
		if (numberOfHiddenInputs > 0) {
			SessionListener listener = ongoing.Get(session);
			if (listener != null) {
				provider.Reset(uri);
			}
			else {
				listener = new JGitUserInteraction.SessionAuthMarker(ongoing);
				ongoing.Put(session, listener);
				session.AddSessionListener(listener);
			}
		}
		if (provider.Get(uri, items)) {
			return items.Stream().Map<string>(new FunctionLambda<CredentialItem, string>((i) => {
				if (i is CredentialItem.Password) {
					return Strings.New(((CredentialItem.Password)i).GetValue());
				}
				else if (i is CredentialItem.StringType) {
					return ((CredentialItem.StringType)i).GetValue();
				}
				return null;
			})).Filter(new PredicateLambda<string>((s) => s != null)).ToArray<string>(new IntFunctionLambda<string[]>((a0_) => new string[a0_]));
		}
		throw new AuthenticationCanceledException();
	}

	public virtual string ResolveAuthPasswordAttempt(ClientSession session) {
		string[] results = Interactive(session, null, null, "", new string[] { SshdText.Get().passwordPrompt }, new bool[] { false });
		return (results == null || results.Length == 0) ? null : results[0];
	}

	public virtual string GetUpdatedPassword(ClientSession session, string prompt, string lang) {
		// TODO Implement password update in password authentication?
		return null;
	}

	/*
	 * Creates a {@link URIish} from the given remote address and user name.
	 *
	 * @param userName
	 *            for the uri
	 * @param remote
	 *            address of the remote host
	 * @return the uri, with {@link SshConstants#SSH_SCHEME} as scheme
	 */
	public static URIish ToURI(string userName, InetSocketAddress remote) {
		string host = remote.GetHostString();
		int port = remote.GetPort();
		return (new URIish()).SetScheme(SshConstants.SSH_SCHEME).SetHost(host).SetPort(port).SetUser(userName);
	}

	/*
	 * A {@link SessionListener} that removes itself from the session when
	 * authentication is done or the session is closed.
	 */
	internal class SessionAuthMarker : SessionListener {
		internal readonly Map<Session, SessionListener> registered;

		public SessionAuthMarker(Map<Session, SessionListener> registered) {
			this.registered = registered;
		}

		public virtual void SessionEvent(Session session, SessionListener.Event @event) {
			if (@event == SessionListener.Event.Authenticated) {
				session.RemoveSessionListener(this);
				registered.Remove(session, this);
			}
		}

		public virtual void SessionClosed(Session session) {
			session.RemoveSessionListener(this);
			registered.Remove(session, this);
		}
	}
}
