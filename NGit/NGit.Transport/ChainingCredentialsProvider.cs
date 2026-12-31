/*
 * Copyright (C) 2014, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/*
 * A credentials provider chaining multiple credentials providers
 *
 * @since 3.5
 */
public class ChainingCredentialsProvider : CredentialsProvider {
	private List<CredentialsProvider> credentialProviders;

	/*
	 * Create a new chaining credential provider. This provider tries to
	 * retrieve credentials from the chained credential providers in the order
	 * they are given here. If multiple providers support the requested items
	 * and have non-null credentials the first of them will be used.
	 *
	 * @param providers
	 *            credential providers asked for credentials in the order given
	 *            here
	 */
	public ChainingCredentialsProvider(params CredentialsProvider[] providers) {
		this.credentialProviders = new ArrayList<CredentialsProvider>(Arrays.AsList<CredentialsProvider>(providers));
	}

	public override bool IsInteractive {
		get {
			foreach (CredentialsProvider p in credentialProviders) {
				if (p.IsInteractive) {
					return true;
				}
			}
			return false;
		}
	}

	public override bool Supports(params CredentialItem[] items) {
		foreach (CredentialsProvider p in credentialProviders) {
			if (p.Supports(items)) {
				return true;
			}
		}
		return false;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Populates the credential items with the credentials provided by the first
	 * credential provider in the list which populates them with non-null values
	 *
	 * @see org.eclipse.jgit.transport.CredentialsProvider#supports(org.eclipse.jgit.transport.CredentialItem[])
	 */
	public override bool Get(URIish uri, params CredentialItem[] items) {
		foreach (CredentialsProvider p in credentialProviders) {
			if (p.Supports(items)) {
				if (!p.Get(uri, items)) {
					if (p.IsInteractive) {
						return false;
						// user cancelled the request
					}
					continue;
				}
				if (CredentialsProvider.IsAnyNull(items)) {
					continue;
				}
				return true;
			}
		}
		return false;
	}
}
