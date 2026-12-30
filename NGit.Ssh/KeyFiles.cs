using System.Buffers.Binary;
using System.Text;

namespace NGit.Transport.Sshnet;

/// <summary>Finds the public half of a key without its passphrase.</summary>
static class KeyFiles
{
	/// <summary>From a line "type key comment".</summary>
	public static byte[]? ReadPublic(string file)
	{
		try {
			string[] parts = File.ReadAllText(file).Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
			return parts.Length > 1 && Convert.FromBase64String(parts[1]) is var key && KnownHosts.TypeOf(key) == parts[0] ? key : null;
		} catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
			return null;
		}
	}

	/// <summary>From the private file itself if it has the format of OpenSSH, which names the public key in clear text; else from the file beside it.</summary>
	public static byte[]? PublicOf(string file) => FromOpenSsh(File.ReadAllText(file)) ?? ReadPublic(file + ".pub");

	static byte[]? FromOpenSsh(string text)
	{
		const string begin = "-----BEGIN OPENSSH PRIVATE KEY-----", end = "-----END OPENSSH PRIVATE KEY-----";
		int from = text.IndexOf(begin, StringComparison.Ordinal), to = text.IndexOf(end, StringComparison.Ordinal);
		if (from < 0 || to < from)
			return null;
		try {
			ReadOnlySpan<byte> all = Convert.FromBase64String(text[(from + begin.Length)..to]);
			ReadOnlySpan<byte> magic = "openssh-key-v1\0"u8;
			if (!all.StartsWith(magic))
				return null;
			all = all[magic.Length..];
			for (int i = 0; i < 3; i++) // The cipher, the function for its key, and the options of that.
				all = all[(4 + BinaryPrimitives.ReadInt32BigEndian(all))..];
			all = all[4..]; // How many keys there are: always one.
			byte[] key = all.Slice(4, BinaryPrimitives.ReadInt32BigEndian(all)).ToArray();
			return KnownHosts.TypeOf(key) == null ? null : key;
		} catch (Exception e) when (e is FormatException or ArgumentOutOfRangeException) {
			return null;
		}
	}
}
