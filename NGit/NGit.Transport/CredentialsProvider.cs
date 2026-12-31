/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>,
 * Copyright (C) 2010, Stefan Lay <stefan.lay@sap.com> and others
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
/// Provide credentials for use in connecting to Git repositories.
///
/// Implementors are strongly encouraged to support at least the minimal
/// <see cref="CredentialItem.Username"/> and
/// <see cref="CredentialItem.Password"/> items. More
/// sophisticated implementors may implement additional types, such as
/// <see cref="CredentialItem.StringType"/>.
///
/// CredentialItems are usually presented in bulk, allowing implementors to
/// combine them into a single UI widget and streamline the authentication
/// process for an end-user.
/// </summary>
/// <seealso cref="UsernamePasswordCredentialsProvider"/>
public abstract class CredentialsProvider {
	private static volatile CredentialsProvider defaultProvider;

	/// <summary>Get the default credentials provider, or null.</summary>
	/// <returns>the default credentials provider, or null.</returns>
	public static CredentialsProvider GetDefault() {
		return defaultProvider;
	}

	/// <summary>Set the default credentials provider.</summary>
	/// <param name="p">the new default provider, may be null to select no default.</param>
	public static void SetDefault(CredentialsProvider p) {
		defaultProvider = p;
	}

	/// <summary>Whether any of the passed items is null</summary>
	/// <param name="items">credential items to check</param>
	/// <returns>
	/// <c>true</c> if any of the passed items is null, <c>false</c>
	///         otherwise
	/// </returns>
	protected internal static bool IsAnyNull(params CredentialItem[] items) {
		foreach (CredentialItem i in items) {
			if (i == null) {
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// Check if the provider is interactive with the end-user.
	///
	/// An interactive provider may try to open a dialog box, or prompt for input
	/// on the terminal, and will wait for a user response. A non-interactive
	/// provider will either populate CredentialItems, or fail.
	/// </summary>
	/// <value><c>true</c> if the provider is interactive with the end-user.</value>
	public abstract bool IsInteractive { get; }

	/// <summary>
	/// Check if the provider can supply the necessary
	/// <see cref="CredentialItem"/>s.
	/// </summary>
	/// <param name="items">the items the application requires to complete authentication.</param>
	/// <returns>
	/// <c>true</c> if this
	///         <see cref="CredentialsProvider"/> supports
	///         all of the items supplied.
	/// </returns>
	public abstract bool Supports(params CredentialItem[] items);

	/// <summary>Ask for the credential items to be populated.</summary>
	/// <param name="uri">the URI of the remote resource that needs authentication.</param>
	/// <param name="items">the items the application requires to complete authentication.</param>
	/// <returns>
	/// <c>true</c> if the request was successful and values were
	///         supplied; <c>false</c> if the user canceled the request and did
	///         not supply all requested values.
	/// </returns>
	/// <exception cref="UnsupportedCredentialItem">if one of the items supplied is not supported.</exception>
	public abstract bool Get(URIish uri, params CredentialItem[] items);

	/// <summary>Ask for the credential items to be populated.</summary>
	/// <param name="uri">the URI of the remote resource that needs authentication.</param>
	/// <param name="items">the items the application requires to complete authentication.</param>
	/// <returns>
	/// <c>true</c> if the request was successful and values were
	///         supplied; <c>false</c> if the user canceled the request and did
	///         not supply all requested values.
	/// </returns>
	/// <exception cref="UnsupportedCredentialItem">if one of the items supplied is not supported.</exception>
	public virtual bool Get(URIish uri, List<CredentialItem> items) {
		return Get(uri, items.ToArray<CredentialItem>(new CredentialItem[0]));
	}

	/// <summary>Reset the credentials provider for the given URI</summary>
	/// <param name="uri">a <see cref="URIish"/> object.</param>
	public virtual void Reset(URIish uri) {
		// default does nothing
	}
}
