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
using CredentialItem = NGit.Transport.CredentialItem;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using IClientSession = SshdSharp.Client.Session.IClientSession;
using ISession = SshdSharp.Common.Session.ISession;
using ISessionListener = SshdSharp.Common.Session.ISessionListener;
using IUserInteraction = SshdSharp.Client.Auth.Keyboard.IUserInteraction;
using SshConstants = NGit.Transport.SshConstants;
using URIish = NGit.Transport.URIish;

/// <summary>
/// A <see cref="IUserInteraction"/> callback implementation based on a
/// <see cref="CredentialsProvider"/>.
/// </summary>
public class JGitUserInteraction : IUserInteraction {
	private readonly CredentialsProvider provider;

	/// <summary>
	/// We need to reset the JGit credentials provider if we have repeated
	/// attempts.
	/// </summary>
	private readonly Map<ISession, ISessionListener> ongoing = new ConcurrentHashMap<ISession, ISessionListener>();

	/// <summary>
	/// Creates a new <see cref="JGitUserInteraction"/> for interactive password input
	/// based on the given <see cref="CredentialsProvider"/>.
	/// </summary>
	/// <param name="provider">to use</param>
	public JGitUserInteraction(CredentialsProvider provider) {
		this.provider = provider;
	}

	public virtual bool IsInteractionAllowed(IClientSession session) {
		return provider != null && provider.IsInteractive;
	}

	public virtual string[] Interactive(IClientSession session, string name, string instruction, string lang, string[] prompt, bool[] echo) {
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
		URIish uri = ToURI(session.Username, (InetSocketAddress)session.ConnectAddress);
		// Reset the provider for this URI if it's not the first attempt and we
		// have hidden inputs. Otherwise add a session listener that will remove
		// itself once authenticated.
		if (numberOfHiddenInputs > 0) {
			ISessionListener listener = ongoing.Get(session);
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
					return Strings.New(((CredentialItem.Password)i).Value);
				}
				else if (i is CredentialItem.StringType) {
					return ((CredentialItem.StringType)i).Value;
				}
				return null;
			})).Filter(new PredicateLambda<string>((s) => s != null)).ToArray<string>(new IntFunctionLambda<string[]>((a0_) => new string[a0_]));
		}
		throw new AuthenticationCanceledException();
	}

	public virtual string ResolveAuthPasswordAttempt(IClientSession session) {
		string[] results = Interactive(session, null, null, "", new string[] { SshdText.Get().passwordPrompt }, new bool[] { false });
		return (results == null || results.Length == 0) ? null : results[0];
	}

	public virtual string GetUpdatedPassword(IClientSession session, string prompt, string lang) {
		// TODO Implement password update in password authentication?
		return null;
	}

	/// <summary>Creates a <see cref="URIish"/> from the given remote address and user name.</summary>
	/// <param name="userName">for the uri</param>
	/// <param name="remote">address of the remote host</param>
	/// <returns>the uri, with <see cref="SshConstants.SshScheme"/> as scheme</returns>
	public static URIish ToURI(string userName, InetSocketAddress remote) {
		string host = remote.GetHostString();
		int port = remote.GetPort();
		return (new URIish()).SetScheme(SshConstants.SshScheme).SetHost(host).SetPort(port).SetUser(userName);
	}

	/// <summary>
	/// A <see cref="ISessionListener"/> that removes itself from the session when
	/// authentication is done or the session is closed.
	/// </summary>
	internal class SessionAuthMarker : ISessionListener {
		internal readonly Map<ISession, ISessionListener> registered;

		public SessionAuthMarker(Map<ISession, ISessionListener> registered) {
			this.registered = registered;
		}

		public virtual void SessionEvent(ISession session, ISessionListener.Event @event) {
			if (@event == ISessionListener.Event.Authenticated) {
				session.RemoveSessionListener(this);
				registered.Remove(session, this);
			}
		}

		public virtual void SessionClosed(ISession session) {
			session.RemoveSessionListener(this);
			registered.Remove(session, this);
		}
	}
}
