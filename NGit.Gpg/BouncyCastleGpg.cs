using NGit.Api.Errors;
using NGit.Transport;
using Org.BouncyCastle.Bcpg;
using Org.BouncyCastle.Bcpg.OpenPgp;
using Org.BouncyCastle.Bcpg.Sig;
using Org.BouncyCastle.Crypto.Parameters;

namespace NGit.Gpg.Bc;

/// <summary>Makes NGit sign and verify with OpenPGP. It takes the place of JGit's module org.eclipse.jgit.gpg.bc.</summary>
public static class BouncyCastleGpg
{
	/// <param name="folder">The folder of GnuPG; the one that gpg would use if it is null.</param>
	public static void Register(string? folder = null)
	{
		Signers.Set(GpgConfig.GpgFormat.OPENPGP, new BouncyCastleGpgSigner(folder));
		SignatureVerifiers.Set(GpgConfig.GpgFormat.OPENPGP, new BouncyCastleGpgSignatureVerifier(folder));
	}
}

/// <summary>Signs with a key of GnuPG.</summary>
/// <param name="folder">The folder of GnuPG; the one that gpg would use if it is null.</param>
public sealed class BouncyCastleGpgSigner(string? folder = null) : Signer
{
	readonly KeyRing ring = new(folder ?? KeyRing.FindFolder());

	static string NameOf(GpgConfig config, PersonIdent committer, string? signingKey) =>
		(signingKey ?? config.GetSigningKey()) is { Length: > 0 } name ? name : $"<{committer.GetEmailAddress()}>";

	public GpgSignature Sign(Repository repository, GpgConfig config, byte[] data, PersonIdent committer, string signingKey, CredentialsProvider credentialsProvider)
	{
		try {
			var (key, open) = ring.FindSecret(NameOf(config, committer, signingKey));
			PgpPrivateKey secret = open(() => Ask(credentialsProvider, key.Key));
			var generator = new PgpSignatureGenerator(key.Key.Algorithm, HashFor(secret));
			generator.InitSign(PgpSignature.BinaryDocument, secret);
			var details = new PgpSignatureSubpacketGenerator();
			details.SetIssuerFingerprint(false, key.Key);
			// GnuPG also adds the address of the signer.
			string? address = committer.GetEmailAddress();
			if (key.UserIds is [{ Length: > 0 } first, ..] && (string.IsNullOrEmpty(address) || !key.UserIds.Any(id => id.Contains(address))))
				address = UserId.Address(first) ?? first;
			if (!string.IsNullOrEmpty(address))
				details.AddSignerUserId(false, address);
			generator.SetHashedSubpackets(details.Generate());
			generator.Update(data);
			var signature = new MemoryStream();
			using (ArmoredOutputStream armored = ArmoredOutputStream.Build().ClearHeaders().Build(signature))
				generator.Generate().Encode(armored);
			return new(signature.ToArray());
		} catch (Exception e) when (e is PgpException or IOException or UnauthorizedAccessException) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/// <summary>Finds the key, but does not ask for its passphrase.</summary>
	public bool CanLocateSigningKey(Repository repository, GpgConfig config, PersonIdent committer, string signingKey, CredentialsProvider credentialsProvider)
	{
		try {
			ring.FindSecret(NameOf(config, committer, signingKey));
			return true;
		} catch (Exception e) when (e is PgpException or IOException or UnauthorizedAccessException) {
			return false;
		}
	}

	static char[] Ask(CredentialsProvider? provider, PgpPublicKey key)
	{
		if (provider == null)
			throw new PgpException("The key has a passphrase, and there is no credentials provider to ask for it");
		var passphrase = new CredentialItem.Password("Passphrase");
		if (!provider.Get(new URIish(), new CredentialItem.InformationalMessage($"GPG Key (fingerprint {Convert.ToHexString(key.GetFingerprint())})"), passphrase))
			throw new CanceledException("Signing was cancelled");
		return passphrase.GetValue() ?? [];
	}

	/// <summary>GnuPG refuses a digest that is shorter than an elliptic curve.</summary>
	static HashAlgorithmTag HashFor(PgpPrivateKey key) => key.Key is ECPrivateKeyParameters { Parameters.N.BitLength: var bits } && bits > 256 ? bits > 384 ? HashAlgorithmTag.Sha512 : HashAlgorithmTag.Sha384
		: key.Key is Ed448PrivateKeyParameters ? HashAlgorithmTag.Sha512 : HashAlgorithmTag.Sha256;
}

/// <summary>Verifies signatures with the public keys of GnuPG.</summary>
/// <param name="folder">The folder of GnuPG; the one that gpg would use if it is null.</param>
public sealed class BouncyCastleGpgSignatureVerifier(string? folder = null) : SignatureVerifier
{
	const string name = "bc";

	readonly KeyRing ring = new(folder ?? KeyRing.FindFolder());

	public string GetName() => name;

	public void Clear() => ring.Clear();

	static PgpSignature Parse(byte[] text)
	{
		try {
			using Stream stream = PgpUtilities.GetDecoderStream(new MemoryStream(text));
			PgpObject? found = new PgpObjectFactory(stream).NextPgpObject();
			if (found is PgpCompressedData compressed)
				found = new PgpObjectFactory(compressed.GetDataStream()).NextPgpObject();
			return found is PgpSignatureList { Count: > 0 } all ? all[0] : throw new JGitInternalException("Signature does not decode into a signature object");
		} catch (Exception e) when (e is PgpException or IOException or ArgumentException) {
			throw new JGitInternalException("Signature cannot be parsed", e);
		}
	}

	public SignatureVerifier.SignatureVerification Verify(Repository repository, GpgConfig config, byte[] data, byte[] signatureData)
	{
		PgpSignature signature = Parse(signatureData);
		PgpSignatureSubpacketVector? details = signature.GetHashedSubPackets();
		string? fingerprint = details?.GetIssuerFingerprint() is { } issuer ? Convert.ToHexStringLower(issuer.GetFingerprint()) : null;
		string? signer = details?.GetSignerUserId() is { Length: > 0 } user ? UserId.Address(user) ?? user : null;
		string keyId = signature.KeyId == 0 ? "" : signature.KeyId.ToString("x16");
		var created = new Sharpen.Date(new DateTimeOffset(signature.CreationTime).ToUnixTimeMilliseconds());

		SignatureVerifier.SignatureVerification Unknown(string message) => new(name, created, signer, fingerprint, signer, false, false, SignatureVerifier.TrustLevel.UNKNOWN, message);
		if (fingerprint != null && !fingerprint.EndsWith(keyId, StringComparison.Ordinal) && fingerprint.Length == 40) // In version 6 the key ID is the beginning.
			return Unknown($"Inconsistent signature; key ID {keyId} does not match issuer fingerprint {fingerprint}");
		fingerprint ??= keyId.Length > 0 ? keyId : null;
		if (fingerprint == null && signer == null)
			return Unknown("No way to determine a public key from the signature");

		FoundKey? found;
		try {
			found = ring.FindPublic(fingerprint ?? "", signer == null ? null : $"<{signer}>");
		} catch (Exception e) when (e is PgpException or IOException or UnauthorizedAccessException) {
			throw new JGitInternalException("Error occurred while looking for public key", e);
		}
		if (found == null)
			return Unknown("No public key found to verify the signature");
		if (fingerprint != null && !found.IsExact)
			return Unknown($"No signing key found for key fingerprint {fingerprint}");

		bool isVerified;
		try {
			signature.InitVerify(found.Key);
			signature.Update(data);
			// Others are for keys and must not stand for a signature of data.
			isVerified = signature.Verify() && signature.SignatureType is PgpSignature.BinaryDocument or PgpSignature.CanonicalTextDocument;
		} catch (Exception e) when (e is PgpException or ArgumentException) {
			throw new JGitInternalException("Signature verification failed", e);
		}
		string? owner = found.UserIds.FirstOrDefault(id => signer != null && UserId.IsMatch(id, $"<{signer}>")) ?? found.UserIds.FirstOrDefault() ?? signer;
		return new(name, created, signer, fingerprint, owner, isVerified, found.IsExpired(signature.CreationTime), found.IsRevoked ? SignatureVerifier.TrustLevel.NEVER : Trust(found.Main.GetTrustData()), found.IsRevoked ? "The key is revoked" : null);
	}

	/// <summary>GnuPG may write a packet with its trust behind a key. The file "trustdb.gpg" is not read.</summary>
	static SignatureVerifier.TrustLevel Trust(byte[]? packet) => packet is [_, _, (byte)'g', (byte)'p', (byte)'g', _, ..] ? (packet[0] & 0x0F) switch {
		3 => SignatureVerifier.TrustLevel.NEVER,
		4 => SignatureVerifier.TrustLevel.MARGINAL,
		5 => SignatureVerifier.TrustLevel.FULL,
		6 => SignatureVerifier.TrustLevel.ULTIMATE,
		_ => SignatureVerifier.TrustLevel.UNKNOWN,
	} : SignatureVerifier.TrustLevel.UNKNOWN;
}
