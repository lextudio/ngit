/*
 * Copyright (C) 2010, 2021 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using UnsupportedCredentialItem = NGit.Errors.UnsupportedCredentialItem;

/// <summary>
/// Simple <see cref="CredentialsProvider"/> that always
/// uses the same information.
/// </summary>
public class UsernamePasswordCredentialsProvider : CredentialsProvider {
	private string username;

	private char[] password;

	/// <summary>Initialize the provider with a single username and password.</summary>
	/// <param name="username">user name</param>
	/// <param name="password">password</param>
	public UsernamePasswordCredentialsProvider(string username, string password) : this(username, password.ToCharArray()) {
	}

	/// <summary>Initialize the provider with a single username and password.</summary>
	/// <param name="username">user name</param>
	/// <param name="password">password</param>
	public UsernamePasswordCredentialsProvider(string username, char[] password) {
		this.username = username;
		this.password = password;
	}

	public override bool IsInteractive => false;

	public override bool Supports(params CredentialItem[] items) {
		foreach (CredentialItem i in items) {
			if (i is CredentialItem.InformationalMessage) {
				continue;
			}
			if (i is CredentialItem.Username) {
				continue;
			}
			if (i is CredentialItem.Password) {
				continue;
			}
			if (i is CredentialItem.StringType) {
				if (i.PromptText.Equals("Password: ")) {
					//$NON-NLS-1$
					continue;
				}
			}
			return false;
		}
		return true;
	}

	public override bool Get(URIish uri, params CredentialItem[] items) {
		foreach (CredentialItem i in items) {
			if (i is CredentialItem.InformationalMessage) {
				continue;
			}
			if (i is CredentialItem.Username) {
				((CredentialItem.Username)i).SetValue(username);
				continue;
			}
			if (i is CredentialItem.Password) {
				((CredentialItem.Password)i).SetValue(password);
				continue;
			}
			if (i is CredentialItem.StringType) {
				if (i.PromptText.Equals("Password: ")) {
					//$NON-NLS-1$
					((CredentialItem.StringType)i).SetValue(Strings.New(password));
					continue;
				}
			}
			throw new UnsupportedCredentialItem(uri, i.GetType().GetName() + ":" + i.PromptText);
			//$NON-NLS-1$
		}
		return true;
	}

	/// <summary>Destroy the saved username and password..</summary>
	public virtual void Clear() {
		username = null;
		if (password != null) {
			Arrays.Fill(password, unchecked((char)(0)));
			password = null;
		}
	}
}
