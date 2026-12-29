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
using JGitText = NGit.Internal.JGitText;

/*
 * The required information to verify the push.
 * <p>
 * A valid certificate will not return null from any getter methods; callers may
 * assume that any null value indicates a missing or invalid certificate.
 *
 * @since 4.0
 */
public class PushCertificate {
	/* Verification result of the nonce returned during push. */
	public class NonceStatus : Sharpen.Enum {
		/* Nonce was not expected, yet client sent one anyway. */
		public static readonly NonceStatus UNSOLICITED = (NonceStatus)new NonceStatus().Init("UNSOLICITED", 0);

		/* Nonce is invalid and did not match server's expectations. */
		public static readonly NonceStatus BAD = (NonceStatus)new NonceStatus().Init("BAD", 1);

		/* Nonce is required, but was not sent by client. */
		public static readonly NonceStatus MISSING = (NonceStatus)new NonceStatus().Init("MISSING", 2);

		/*
		 * Received nonce matches sent nonce, or is valid within the accepted slop
		 * window.
		 */
		public static readonly NonceStatus OK = (NonceStatus)new NonceStatus().Init("OK", 3);

		/* Received nonce is valid, but outside the accepted slop window. */
		public static readonly NonceStatus SLOP = (NonceStatus)new NonceStatus().Init("SLOP", 4);

		private static readonly NonceStatus[] values_ = { UNSOLICITED, BAD, MISSING, OK, SLOP };

		public static NonceStatus[] Values() {
			return (NonceStatus[])values_.Clone();
		}

		public static NonceStatus ValueOf(string name) {
			return (NonceStatus)Sharpen.Enum.ValueOf(typeof(NonceStatus), name);
		}
	}

	private readonly string version;

	private readonly PushCertificateIdent pusher;

	private readonly string pushee;

	private readonly string nonce;

	private readonly PushCertificate.NonceStatus nonceStatus;

	private readonly List<ReceiveCommand> commands;

	private readonly List<string> pushOptions;

	private readonly string signature;

	internal PushCertificate(string version, PushCertificateIdent pusher, string pushee, string nonce, PushCertificate.NonceStatus nonceStatus, List<ReceiveCommand> commands, List<string> pushOptions, string signature) {
		if (version == null || version.IsEmpty()) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidField, PushCertificateParser.VERSION));
		}
		if (pusher == null) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidField, PushCertificateParser.PUSHER));
		}
		if (nonce == null || nonce.IsEmpty()) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidField, PushCertificateParser.NONCE));
		}
		if (nonceStatus == null) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidField, "nonce status"));
			//$NON-NLS-1$
		}
		if (commands == null || commands.IsEmpty()) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidField, "command"));
			//$NON-NLS-1$
		}
		if (signature == null || signature.IsEmpty()) {
			throw new System.ArgumentException(JGitText.Get().pushCertificateInvalidSignature);
		}
		if (!signature.StartsWithOrdinal(PushCertificateParser.BEGIN_SIGNATURE) || !signature.EndsWithOrdinal(PushCertificateParser.END_SIGNATURE + '\n')) {
			throw new System.ArgumentException(JGitText.Get().pushCertificateInvalidSignature);
		}
		this.version = version;
		this.pusher = pusher;
		this.pushee = pushee;
		this.nonce = nonce;
		this.nonceStatus = nonceStatus;
		this.commands = commands;
		this.pushOptions = pushOptions;
		this.signature = signature;
	}

	/*
	 * Get the certificate version string.
	 *
	 * @return the certificate version string.
	 * @since 4.1
	 */
	public virtual string GetVersion() {
		return version;
	}

	/*
	 * Get the raw line that signed the cert, as a string.
	 *
	 * @return the raw line that signed the cert, as a string.
	 * @since 4.0
	 */
	public virtual string GetPusher() {
		return pusher.GetRaw();
	}

	/*
	 * Get identity of the pusher who signed the cert.
	 *
	 * @return identity of the pusher who signed the cert.
	 * @since 4.1
	 */
	public virtual PushCertificateIdent GetPusherIdent() {
		return pusher;
	}

	/*
	 * Get URL of the repository the push was originally sent to.
	 *
	 * @return URL of the repository the push was originally sent to.
	 * @since 4.0
	 */
	public virtual string GetPushee() {
		return pushee;
	}

	/*
	 * Get the raw nonce value that was presented by the pusher.
	 *
	 * @return the raw nonce value that was presented by the pusher.
	 * @since 4.1
	 */
	public virtual string GetNonce() {
		return nonce;
	}

	/*
	 * Get verification status of the nonce embedded in the certificate.
	 *
	 * @return verification status of the nonce embedded in the certificate.
	 * @since 4.0
	 */
	public virtual PushCertificate.NonceStatus GetNonceStatus() {
		return nonceStatus;
	}

	/*
	 * Get the list of commands as one string to be feed into the signature
	 * verifier.
	 *
	 * @return the list of commands as one string to be feed into the signature
	 *         verifier.
	 * @since 4.1
	 */
	public virtual List<ReceiveCommand> GetCommands() {
		return commands;
	}

	/*
	 * Get the list of push options that were included in the push certificate.
	 *
	 * @return the push options, or an empty list if none.
	 * @since 7.5
	 */
	public virtual List<string> GetPushOptions() {
		return pushOptions;
	}

	/*
	 * Get the raw signature
	 *
	 * @return the raw signature, consisting of the lines received between the
	 *         lines {@code "----BEGIN GPG SIGNATURE-----\n"} and
	 *         {@code "----END GPG SIGNATURE-----\n}", inclusive.
	 * @since 4.0
	 */
	public virtual string GetSignature() {
		return signature;
	}

	/*
	 * Get text payload of the certificate for the signature verifier.
	 *
	 * @return text payload of the certificate for the signature verifier.
	 * @since 4.1
	 */
	public virtual string ToText() {
		return ToStringBuilder().ToString();
	}

	/*
	 * Get original text payload plus signature
	 *
	 * @return original text payload plus signature; the final output will be
	 *         valid as input to
	 *         {@link org.eclipse.jgit.transport.PushCertificateParser#fromString(String)}.
	 * @since 4.1
	 */
	public virtual string ToTextWithSignature() {
		return ToStringBuilder().Append(signature).ToString();
	}

	private StringBuilder ToStringBuilder() {
		StringBuilder sb = (new StringBuilder()).Append(PushCertificateParser.VERSION).Append(' ').Append(version).Append('\n').Append(PushCertificateParser.PUSHER).Append(' ').Append(GetPusher()).Append('\n');
		if (pushee != null) {
			sb.Append(PushCertificateParser.PUSHEE).Append(' ').Append(pushee).Append('\n');
		}
		sb.Append(PushCertificateParser.NONCE).Append(' ').Append(nonce).Append('\n');
		foreach (string option in pushOptions) {
			sb.Append(PushCertificateParser.PUSH_OPTION).Append(' ').Append(option).Append('\n');
		}
		sb.Append('\n');
		foreach (ReceiveCommand cmd in commands) {
			sb.Append(cmd.GetOldId().Name()).Append(' ').Append(cmd.GetNewId().Name()).Append(' ').Append(cmd.GetRefName()).Append('\n');
		}
		return sb;
	}

	public override int GetHashCode() {
		return signature.GetHashCode();
	}

	public override bool Equals(object o) {
		if (!(o is PushCertificate)) {
			return false;
		}
		PushCertificate p = (PushCertificate)o;
		return version.Equals(p.version) && pusher.Equals(p.pusher) && Objects.Equals(pushee, p.pushee) && nonceStatus == p.nonceStatus && signature.Equals(p.signature) && CommandsEqual(this, p);
	}

	private static bool CommandsEqual(PushCertificate c1, PushCertificate c2) {
		if (c1.commands.Size() != c2.commands.Size()) {
			return false;
		}
		for (int i = 0; i < c1.commands.Size(); i++) {
			ReceiveCommand cmd1 = c1.commands.Get(i);
			ReceiveCommand cmd2 = c2.commands.Get(i);
			if (!cmd1.GetOldId().Equals(cmd2.GetOldId()) || !cmd1.GetNewId().Equals(cmd2.GetNewId()) || !cmd1.GetRefName().Equals(cmd2.GetRefName())) {
				return false;
			}
		}
		return true;
	}

	public override string ToString() {
		return this.GetType().GetSimpleName() + '[' + ToTextWithSignature() + ']';
	}
}
