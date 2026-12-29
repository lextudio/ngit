/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using PersonIdent = NGit.PersonIdent;
using SignatureVerifier = NGit.SignatureVerifier;

/*
 * Utilities for signature verification.
 *
 * @since 5.11
 */
public sealed class SignatureUtils {
	private SignatureUtils() {
		// No instantiation
	}

	/*
	 * Writes information about a signature verification to a string.
	 *
	 * @param verification
	 *            to show
	 * @param creator
	 *            of the object verified; used for time zone information
	 * @param formatter
	 *            to use for dates
	 * @return a textual representation of the {@link SignatureVerification},
	 *         using LF as line separator
	 *
	 * @since 7.0
	 */
	public static string ToString(SignatureVerifier.SignatureVerification verification, PersonIdent creator, GitDateFormatter formatter) {
		StringBuilder result = new StringBuilder();
		if (verification.CreationDate() != null) {
			// Use the creator's timezone for the signature date
			PersonIdent dateId = new PersonIdent(creator, verification.CreationDate().ToInstant());
			result.Append(MessageFormat.Format(JGitText.Get().verifySignatureMade, formatter.FormatDate(dateId)));
			result.Append('\n');
		}
		result.Append(MessageFormat.Format(JGitText.Get().verifySignatureKey, verification.KeyFingerprint().ToUpperCase(Locale.ROOT)));
		result.Append('\n');
		if (!StringUtils.IsEmptyOrNull(verification.Signer())) {
			result.Append(MessageFormat.Format(JGitText.Get().verifySignatureIssuer, verification.Signer()));
			result.Append('\n');
		}
		string msg;
		if (verification.Verified()) {
			if (verification.Expired()) {
				msg = JGitText.Get().verifySignatureExpired;
			}
			else {
				msg = JGitText.Get().verifySignatureGood;
			}
		}
		else {
			msg = JGitText.Get().verifySignatureBad;
		}
		result.Append(MessageFormat.Format(msg, verification.KeyUser()));
		if (!SignatureVerifier.TrustLevel.UNKNOWN.Equals(verification.TrustLevel())) {
			result.Append(' ' + MessageFormat.Format(JGitText.Get().verifySignatureTrust, verification.TrustLevel().Name().ToLowerCase(Locale.ROOT)));
		}
		result.Append('\n');
		msg = verification.Message();
		if (!StringUtils.IsEmptyOrNull(msg)) {
			result.Append(msg);
			result.Append('\n');
		}
		return result.ToString();
	}
}
