using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Bcpg;
using Org.BouncyCastle.Bcpg.OpenPgp;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;

namespace NGit.Gpg.Bc;

/// <summary>A file in GnuPG's folder "private-keys-v1.d".</summary>
static class SecretKeyFile
{
	/// <param name="getPassphrase">Called only for a protected key.</param>
	/// <exception cref="PgpException">The key cannot be read, the passphrase is wrong, or it is not the key of <paramref name="publicKey"/>.</exception>
	public static PgpPrivateKey Read(byte[] file, PgpPublicKey publicKey, Func<char[]> getPassphrase)
	{
		try {
			SExpression key = SExpression.Parse(KeyOf(file));
			SExpression values = key.Parts is [_, { Bytes: null } first, ..] ? first : throw new InvalidDataException("The key cannot be read.");
			values = key.Name switch {
				"private-key" => values,
				"protected-private-key" => Unprotect(values, getPassphrase()),
				"shadowed-private-key" => throw new PgpException("The key is on a smart card, which only gpg can use"),
				_ => throw new InvalidDataException($"A key of the kind \"{key.Name}\" is not supported."),
			};
			AsymmetricKeyParameter secret = Create(values, publicKey) ?? throw new PgpException("Secret key does not match public key");
			return new(publicKey.KeyId, publicKey.PublicKeyPacket, secret);
		} catch (Exception e) when (e is InvalidDataException or InvalidCipherTextException or CryptographicException or ArgumentException or ArithmeticException) {
			throw new PgpException(e.Message, e);
		}
	}

	/// <summary>Newer files have lines "Name: value", and a value goes on in lines that begin with a space.</summary>
	static byte[] KeyOf(byte[] file)
	{
		if (file is [(byte)'(', ..])
			return file;
		string[] lines = Encoding.Latin1.GetString(file).Split('\n');
		int start = Array.FindIndex(lines, l => l.StartsWith("Key:", StringComparison.OrdinalIgnoreCase));
		if (start < 0)
			throw new InvalidDataException("The file has no key.");
		// A line goes on without the one space; so a token, or a number in hex, may be in two parts.
		return Encoding.Latin1.GetBytes(string.Concat(lines.Skip(start + 1).TakeWhile(l => l.StartsWith(' ')).Select(l => l[1..].TrimEnd('\r')).Prepend(lines[start][4..].TrimEnd('\r'))));
	}

	// ---- protection

	/// <summary>Puts the secret values into the place of "(protected mode (options) encrypted)".</summary>
	static SExpression Unprotect(SExpression values, char[] passphrase)
	{
		if (values.Find("protected") is not { Parts: [_, { Bytes: not null } mode, { Parts: [{ Parts: [_, { Bytes: { } salt }, { Bytes: not null } count] }, { Bytes: { } nonce }] }, { Bytes: { } encrypted }] } hidden)
			throw new InvalidDataException("The protection of the key cannot be read.");
		if (!int.TryParse(count.Name, NumberStyles.None, CultureInfo.InvariantCulture, out int octets))
			throw new InvalidDataException("The protection of the key cannot be read.");
		byte[] utf8 = Encoding.UTF8.GetBytes(passphrase);
		byte[] key = DeriveKey(utf8, salt, octets);
		try {
			byte[] plain = mode.Name switch {
				"openpgp-s2k3-ocb-aes" => DecryptOcb(key, nonce, encrypted, SExpression.List(values.Parts.Where(p => p != hidden)).Encode()),
				"openpgp-s2k3-sha1-aes-cbc" => DecryptCbc(key, nonce, encrypted),
				_ => throw new InvalidDataException($"The protection \"{mode.Name}\" is not supported."),
			};
			// "((d ...)(p ...))", and for CBC with a digest: "((...)(hash sha1 ...))".
			SExpression secret = SExpression.Parse(plain);
			CryptographicOperations.ZeroMemory(plain);
			SExpression clear = SExpression.List(values.Parts.SelectMany(p => p == hidden ? secret.Parts[0].Parts : [p]));
			if (mode.Name == "openpgp-s2k3-sha1-aes-cbc" && !(secret.Find("hash") is { Parts: [_, _, { Bytes: { } digest }] } && CryptographicOperations.FixedTimeEquals(digest, SHA1.HashData(clear.Encode()))))
				throw new InvalidDataException("The digest of the key is wrong.");
			return clear;
		} finally {
			CryptographicOperations.ZeroMemory(utf8);
			CryptographicOperations.ZeroMemory(key);
		}
	}

	/// <summary>The "iterated and salted" function of OpenPGP with SHA-1, for a key of 128 bits.</summary>
	static byte[] DeriveKey(byte[] passphrase, byte[] salt, int octets)
	{
		byte[] block = [.. salt, .. passphrase];
		using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
		for (int left = Math.Max(octets, block.Length); left > 0; left -= block.Length)
			hash.AppendData(block, 0, Math.Min(left, block.Length));
		CryptographicOperations.ZeroMemory(block);
		return hash.GetHashAndReset()[..16];
	}

	static byte[] DecryptCbc(byte[] key, byte[] iv, byte[] encrypted)
	{
		using var aes = Aes.Create();
		aes.Key = key;
		return aes.DecryptCbc(encrypted, iv, PaddingMode.None);
	}

	static byte[] DecryptOcb(byte[] key, byte[] nonce, byte[] encrypted, byte[] associated)
	{
		var cipher = new OcbBlockCipher(new AesEngine(), new AesEngine());
		cipher.Init(false, new AeadParameters(new KeyParameter(key), 128, nonce, associated));
		byte[] plain = new byte[cipher.GetOutputSize(encrypted.Length)];
		int length = cipher.ProcessBytes(encrypted, 0, encrypted.Length, plain, 0);
		cipher.DoFinal(plain, length);
		return plain;
	}

	// ---- keys

	/// <summary>Null if the values do not belong to the public key.</summary>
	static AsymmetricKeyParameter? Create(SExpression values, PgpPublicKey publicKey)
	{
		BigInteger Number(string name) => new(1, values.Value(name));
		switch (publicKey.GetKey()) {
			case RsaKeyParameters rsa when values.Name == "rsa":
				BigInteger d = Number("d"), p = Number("p"), q = Number("q");
				return !Number("n").Equals(rsa.Modulus) || !p.Multiply(q).Equals(rsa.Modulus) ? null
					: new RsaPrivateCrtKeyParameters(rsa.Modulus, rsa.Exponent, d, p, q, d.Mod(p.Subtract(BigInteger.One)), d.Mod(q.Subtract(BigInteger.One)), q.ModInverse(p));
			case DsaPublicKeyParameters dsa when values.Name == "dsa":
				BigInteger x = Number("x");
				return dsa.Parameters.G.ModPow(x, dsa.Parameters.P).Equals(dsa.Y) ? new DsaPrivateKeyParameters(x, dsa.Parameters) : null;
			case Ed25519PublicKeyParameters ed25519 when values.Name == "ecc":
				var secret25519 = new Ed25519PrivateKeyParameters(Seed(values.Value("d"), Ed25519PrivateKeyParameters.KeySize));
				return secret25519.GeneratePublicKey().GetEncoded().AsSpan().SequenceEqual(ed25519.GetEncoded()) ? secret25519 : null;
			case Ed448PublicKeyParameters ed448 when values.Name == "ecc":
				var secret448 = new Ed448PrivateKeyParameters(Seed(values.Value("d"), Ed448PrivateKeyParameters.KeySize));
				return secret448.GeneratePublicKey().GetEncoded().AsSpan().SequenceEqual(ed448.GetEncoded()) ? secret448 : null;
			case ECPublicKeyParameters curve when values.Name == "ecc":
				BigInteger number = Number("d");
				return curve.Parameters.G.Multiply(number).Normalize().Equals(curve.Q.Normalize()) ? new ECPrivateKeyParameters("ECDSA", number, curve.Parameters) : null;
			default:
				return null;
		}
	}

	/// <summary>GnuPG may leave zeros out, or put one before the seed.</summary>
	static byte[] Seed(byte[] value, int size) => value.Length > size ? value[^size..] : [.. new byte[size - value.Length], .. value];
}
