using System.Buffers.Binary;
using NGit.Util;
using Org.BouncyCastle.Bcpg;
using Org.BouncyCastle.Bcpg.OpenPgp;

namespace NGit.Gpg.Bc;

/// <summary>A public key that was looked for.</summary>
/// <param name="IsExact">The key itself was named, not only its owner or the main key.</param>
sealed record FoundKey(PgpPublicKey Key, PgpPublicKey Main, bool IsExact)
{
	public string[] UserIds => [.. Main.GetUserIds()];

	/// <summary>If the key was valid at a time.</summary>
	public bool IsExpired(DateTime at) => IsExpired(Main, Main.GetValidSeconds(), at) || Key != Main && IsExpired(Key, Key.GetValidSeconds(Main), at);

	public bool IsRevoked => Main.HasRevocation() || Key.HasRevocation();

	static bool IsExpired(PgpPublicKey key, long seconds, DateTime at) => seconds > 0 && key.CreationTime.AddSeconds(seconds) < at;
}

/// <summary>GnuPG's folder: public keys in "pubring.kbx" or "pubring.gpg", private ones in "private-keys-v1.d" or "secring.gpg".</summary>
sealed class KeyRing(string folder)
{
	string Keybox => Path.Combine(folder, "pubring.kbx");
	string PublicRing => Path.Combine(folder, "pubring.gpg");
	string SecretRing => Path.Combine(folder, "secring.gpg");
	string SecretFolder => Path.Combine(folder, "private-keys-v1.d");

	readonly Dictionary<string, (DateTime Time, long Length, PgpPublicKeyRing[] Rings)> read = [];

	/// <summary>The folder that GnuPG would use.</summary>
	public static string FindFolder()
	{
		SystemReader system = SystemReader.GetInstance();
		if (system.Getenv("GNUPGHOME") is { Length: > 0 } named && Directory.Exists(named))
			return named;
		if (OperatingSystem.IsWindows() && system.Getenv("APPDATA") is { Length: > 0 } data && Path.Combine(data, "gnupg") is var windows && Directory.Exists(windows))
			return windows;
		return Path.Combine(FS.DETECTED.UserHome().GetPath(), ".gnupg");
	}

	/// <summary>Reads the files of public keys again at the next question.</summary>
	public void Clear()
	{
		lock (read)
			read.Clear();
	}

	// ---- public keys

	PgpPublicKeyRing[] Read(string file, Func<string, IEnumerable<PgpPublicKeyRing>> parse)
	{
		var info = new FileInfo(file);
		if (!info.Exists)
			return [];
		lock (read) {
			if (read.TryGetValue(file, out var known) && known.Time == info.LastWriteTimeUtc && known.Length == info.Length)
				return known.Rings;
			PgpPublicKeyRing[] rings = [.. parse(file)];
			read[file] = (info.LastWriteTimeUtc, info.Length, rings);
			return rings;
		}
	}

	/// <summary>Each part of a keybox has its length before it, its type (2 for OpenPGP) in the byte 4, and at 8 and 12 where the keys are in it, in the form of OpenPGP.</summary>
	static IEnumerable<PgpPublicKeyRing> ReadKeybox(string file)
	{
		byte[] all = File.ReadAllBytes(file);
		for (int at = 0; at + 16 <= all.Length;) {
			uint length = BinaryPrimitives.ReadUInt32BigEndian(all.AsSpan(at));
			if (length < 16 || length > all.Length - at)
				throw new InvalidDataException($"{file} is damaged.");
			uint from = BinaryPrimitives.ReadUInt32BigEndian(all.AsSpan(at + 8)), size = BinaryPrimitives.ReadUInt32BigEndian(all.AsSpan(at + 12));
			if (all[at + 4] == 2 && from <= length && size <= length - from && TryParse(() => new PgpPublicKeyRing(new MemoryStream(all, at + (int)from, (int)size))) is { } ring)
				yield return ring;
			at += (int)length;
		}
	}

	static IEnumerable<PgpPublicKeyRing> ReadRing(string file)
	{
		using Stream stream = PgpUtilities.GetDecoderStream(new MemoryStream(File.ReadAllBytes(file)));
		return [.. new PgpPublicKeyRingBundle(stream).GetKeyRings()];
	}

	/// <summary>A key of a kind that Bouncy Castle does not know is left out.</summary>
	static T? TryParse<T>(Func<T> parse) where T : class
	{
		try {
			return parse();
		} catch (Exception e) when (e is IOException or PgpException or ArgumentException or InvalidOperationException) {
			Sharpen.LoggerFactory.GetLogger(typeof(KeyRing)).Warn("A public key was not read", e);
			return null;
		}
	}

	IEnumerable<PgpPublicKeyRing> PublicRings() => Read(Keybox, ReadKeybox).Concat(Read(PublicRing, ReadRing));

	/// <summary>The key with a fingerprint, or its end; without that, one of the owner.</summary>
	public FoundKey? FindPublic(string fingerprint, string? owner) => Choose(PublicRings(), fingerprint, owner).FirstOrDefault();

	/// <summary>The keys that a text names which a user gave, such as "user.signingKey". Those that are no longer valid come last.</summary>
	IEnumerable<FoundKey> FindForSigning(IEnumerable<PgpPublicKeyRing> rings, string text) =>
		Choose(rings, text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text, text).OrderBy(k => k.IsRevoked || k.IsExpired(DateTime.UtcNow));

	static IEnumerable<FoundKey> Choose(IEnumerable<PgpPublicKeyRing> rings, string fingerprint, string? owner)
	{
		PgpPublicKey[][] all = [.. rings.Select(r => r.GetPublicKeys().ToArray()).Where(keys => keys.Length > 0)];
		// "!" is GnuPG's sign for "this key and no other of its owner".
		fingerprint = fingerprint.TrimEnd('!').Replace(" ", "").ToLowerInvariant();
		if (fingerprint.Length >= 8 && fingerprint.All(char.IsAsciiHexDigit)) {
			foreach (PgpPublicKey[] keys in all) {
				if (keys.FirstOrDefault(k => Convert.ToHexStringLower(k.GetFingerprint()).EndsWith(fingerprint, StringComparison.Ordinal)) is not { } named)
					continue;
				if (CanSign(named))
					yield return new(named, keys[0], true);
				else if (named == keys[0] && SigningKey(keys) is { } other)
					yield return new(other, keys[0], false);
			}
		}
		if (owner == null)
			yield break;
		foreach (PgpPublicKey[] keys in all) {
			if (keys[0].GetUserIds().Any(id => UserId.IsMatch(id, owner)) && SigningKey(keys) is { } key)
				yield return new(key, keys[0], false);
		}
	}

	/// <summary>A part of the key that is made for signing, or else the main key if it can sign.</summary>
	static PgpPublicKey? SigningKey(PgpPublicKey[] keys)
	{
		PgpPublicKey[] able = [.. keys.Where(CanSign)];
		return able.FirstOrDefault(k => !k.IsMasterKey && !new FoundKey(k, keys[0], false).IsRevoked && !new FoundKey(k, keys[0], false).IsExpired(DateTime.UtcNow)) ?? able.FirstOrDefault(k => k.IsMasterKey) ?? able.FirstOrDefault();
	}

	static bool CanSign(PgpPublicKey key) => key.GetSignatures().Any(s => (s.GetHashedSubPackets()?.GetKeyFlags() & PgpKeyFlags.CanSign) > 0);

	// ---- private keys

	/// <summary>Finds a key for signing, without its passphrase.</summary>
	/// <param name="name">A key ID, a fingerprint, or a user ID in the ways of GnuPG.</param>
	/// <returns>What gives the private key, with the function that asks for the passphrase.</returns>
	public (FoundKey Key, Func<Func<char[]>, PgpPrivateKey> Open) FindSecret(string name)
	{
		FoundKey[] found = [.. FindForSigning(PublicRings(), name)];
		foreach (FoundKey key in found) {
			string file = Path.Combine(SecretFolder, Convert.ToHexString(KeyGrip.Of(key.Key)) + ".key");
			if (File.Exists(file))
				return (key, getPassphrase => Open(file, () => SecretKeyFile.Read(File.ReadAllBytes(file), key.Key, getPassphrase)));
		}
		PgpSecretKeyRing[] rings = [];
		if (File.Exists(SecretRing)) {
			using Stream stream = PgpUtilities.GetDecoderStream(new MemoryStream(File.ReadAllBytes(SecretRing)));
			rings = [.. new PgpSecretKeyRingBundle(stream).GetKeyRings()];
			// GnuPG's old format, and what "gpg --export-secret-keys" writes. It has the public keys too.
			foreach (FoundKey key in found.Concat(FindForSigning(rings.Select(r => new PgpPublicKeyRing(new MemoryStream([.. r.GetPublicKeys().SelectMany(k => k.GetEncoded())]))), name))) {
				if (rings.Select(r => r.GetSecretKey(key.Key.KeyId)).FirstOrDefault(s => s is { IsPrivateKeyEmpty: false }) is { } secret)
					return (key, getPassphrase => Open(SecretRing, () => Extract(secret, getPassphrase)));
			}
		}
		throw new PgpException(found.Length > 0 ? $"unable to find associated secret key for public key: {Convert.ToHexString(found[0].Key.GetFingerprint())}"
			: File.Exists(Keybox) || File.Exists(PublicRing) || rings.Length > 0 ? $"Unable to find a public-key with key or user id: {name}"
			: $"no keys of GnuPG found in {folder}");
	}

	static PgpPrivateKey Extract(PgpSecretKey secret, Func<char[]> getPassphrase) => secret.KeyEncryptionAlgorithm == SymmetricKeyAlgorithmTag.Null ? secret.ExtractPrivateKey([]) : secret.ExtractPrivateKeyUtf8(getPassphrase());

	static PgpPrivateKey Open(string file, Func<PgpPrivateKey> read)
	{
		try {
			return read();
		} catch (Exception e) when (e is PgpException or IOException or UnauthorizedAccessException) {
			throw new PgpException($"Failed to read the secret key in {file}. Is the entered passphrase correct? {e.Message}", e);
		}
	}
}

/// <summary>User IDs such as "Ada Lovelace &lt;ada@example.com&gt;".</summary>
static class UserId
{
	/// <param name="text">As for GnuPG: "=" before the whole user ID, "&lt;" before the whole address, "@" or "*" or nothing before a part.</param>
	public static bool IsMatch(string userId, string text)
	{
		if (text.Trim().Length == 0 || text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
			return false;
		string rest = text[1..];
		return text[0] switch {
			'=' => userId == rest,
			'<' => rest.IndexOf('>') is > 0 and var end && Address(userId)?.Equals(rest[..end], StringComparison.OrdinalIgnoreCase) == true,
			'@' => rest.Length > 0 && Address(userId)?.Contains(rest, StringComparison.OrdinalIgnoreCase) == true,
			'*' => rest.Length > 0 && userId.Contains(rest, StringComparison.OrdinalIgnoreCase),
			_ => userId.Contains(text, StringComparison.OrdinalIgnoreCase),
		};
	}

	/// <summary>What is between "&lt;" and "&gt;".</summary>
	public static string? Address(string userId) => userId.IndexOf('<') is >= 0 and var from && userId.IndexOf('>', from) is var to && to > from + 1 ? userId[(from + 1)..to] : null;
}
