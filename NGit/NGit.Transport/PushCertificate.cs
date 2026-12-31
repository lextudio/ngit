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

/// <summary>The required information to verify the push.</summary>
/// <remarks>
/// A valid certificate will not return null from any getter methods; callers may
/// assume that any null value indicates a missing or invalid certificate.
/// </remarks>
public class PushCertificate {
	/// <summary>Verification result of the nonce returned during push.</summary>
	public class NonceStatus : Sharpen.Enum {
		/// <summary>Nonce was not expected, yet client sent one anyway.</summary>
		[Sharpen.JavaName("UNSOLICITED")] public static readonly NonceStatus Unsolicited = (NonceStatus)new NonceStatus().Init("UNSOLICITED", 0);

		/// <summary>Nonce is invalid and did not match server's expectations.</summary>
		[Sharpen.JavaName("BAD")] public static readonly NonceStatus Bad = (NonceStatus)new NonceStatus().Init("BAD", 1);

		/// <summary>Nonce is required, but was not sent by client.</summary>
		[Sharpen.JavaName("MISSING")] public static readonly NonceStatus Missing = (NonceStatus)new NonceStatus().Init("MISSING", 2);

		/// <summary>
		/// Received nonce matches sent nonce, or is valid within the accepted slop
		/// window.
		/// </summary>
		[Sharpen.JavaName("OK")] public static readonly NonceStatus Ok = (NonceStatus)new NonceStatus().Init("OK", 3);

		/// <summary>Received nonce is valid, but outside the accepted slop window.</summary>
		[Sharpen.JavaName("SLOP")] public static readonly NonceStatus Slop = (NonceStatus)new NonceStatus().Init("SLOP", 4);

		private static readonly NonceStatus[] values_ = { Unsolicited, Bad, Missing, Ok, Slop };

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
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidField, PushCertificateParser.Version));
		}
		if (pusher == null) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidField, PushCertificateParser.Pusher));
		}
		if (nonce == null || nonce.IsEmpty()) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidField, PushCertificateParser.Nonce));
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
		if (!signature.StartsWithOrdinal(PushCertificateParser.BeginSignature) || !signature.EndsWithOrdinal(PushCertificateParser.EndSignature + '\n')) {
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

	/// <summary>Get the certificate version string.</summary>
	/// <value>the certificate version string.</value>
	public virtual string Version => version;

	/// <summary>Get the raw line that signed the cert, as a string.</summary>
	/// <value>the raw line that signed the cert, as a string.</value>
	public virtual string Pusher => pusher.Raw;

	/// <summary>Get identity of the pusher who signed the cert.</summary>
	/// <value>identity of the pusher who signed the cert.</value>
	public virtual PushCertificateIdent PusherIdent => pusher;

	/// <summary>Get URL of the repository the push was originally sent to.</summary>
	/// <value>URL of the repository the push was originally sent to.</value>
	public virtual string Pushee => pushee;

	/// <summary>Get the raw nonce value that was presented by the pusher.</summary>
	/// <value>the raw nonce value that was presented by the pusher.</value>
	public virtual string Nonce => nonce;

	/// <summary>Get verification status of the nonce embedded in the certificate.</summary>
	/// <returns>verification status of the nonce embedded in the certificate.</returns>
	public virtual PushCertificate.NonceStatus GetNonceStatus() {
		return nonceStatus;
	}

	/// <summary>
	/// Get the list of commands as one string to be feed into the signature
	/// verifier.
	/// </summary>
	/// <value>
	/// the list of commands as one string to be feed into the signature
	///         verifier.
	/// </value>
	public virtual List<ReceiveCommand> Commands => commands;

	/// <summary>Get the list of push options that were included in the push certificate.</summary>
	/// <value>the push options, or an empty list if none.</value>
	public virtual List<string> PushOptions => pushOptions;

	/// <summary>Get the raw signature</summary>
	/// <value>
	/// the raw signature, consisting of the lines received between the
	///         lines <c>"----BEGIN GPG SIGNATURE-----\n"</c> and
	///         <c>"----END GPG SIGNATURE-----\n</c>", inclusive.
	/// </value>
	public virtual string Signature => signature;

	/// <summary>Get text payload of the certificate for the signature verifier.</summary>
	/// <returns>text payload of the certificate for the signature verifier.</returns>
	public virtual string ToText() {
		return ToStringBuilder().ToString();
	}

	/// <summary>Get original text payload plus signature</summary>
	/// <returns>
	/// original text payload plus signature; the final output will be
	///         valid as input to
	///         <see cref="PushCertificateParser.FromString"/>.
	/// </returns>
	public virtual string ToTextWithSignature() {
		return ToStringBuilder().Append(signature).ToString();
	}

	private StringBuilder ToStringBuilder() {
		StringBuilder sb = (new StringBuilder()).Append(PushCertificateParser.Version).Append(' ').Append(version).Append('\n').Append(PushCertificateParser.Pusher).Append(' ').Append(Pusher).Append('\n');
		if (pushee != null) {
			sb.Append(PushCertificateParser.Pushee).Append(' ').Append(pushee).Append('\n');
		}
		sb.Append(PushCertificateParser.Nonce).Append(' ').Append(nonce).Append('\n');
		foreach (string option in pushOptions) {
			sb.Append(PushCertificateParser.PushOption).Append(' ').Append(option).Append('\n');
		}
		sb.Append('\n');
		foreach (ReceiveCommand cmd in commands) {
			sb.Append(cmd.OldId.Name()).Append(' ').Append(cmd.NewId.Name()).Append(' ').Append(cmd.RefName).Append('\n');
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
			if (!cmd1.OldId.Equals(cmd2.OldId) || !cmd1.NewId.Equals(cmd2.NewId) || !cmd1.RefName.Equals(cmd2.RefName)) {
				return false;
			}
		}
		return true;
	}

	public override string ToString() {
		return this.GetType().GetSimpleName() + '[' + ToTextWithSignature() + ']';
	}
}
