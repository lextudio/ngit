using System.Buffers.Binary;
using System.IO.Enumeration;
using System.Security.Cryptography;
using System.Text;

namespace NGit.Transport.Sshnet;

enum HostKeyState { Unknown, Known, Changed, Revoked }

/// <summary>The keys of servers in files like <c>~/.ssh/known_hosts</c>. New ones go into the first.</summary>
sealed class KnownHosts(IReadOnlyList<string> files)
{
	/// <param name="Text">The whole line.</param>
	public sealed record Entry(string File, string Text, string? Marker, string Hosts, byte[] Key);

	static IEnumerable<Entry> Read(string file)
	{
		string[] lines;
		try {
			lines = File.ReadAllLines(file);
		} catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) {
			yield break;
		}
		foreach (string line in lines) {
			string[] parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
			int first = parts.Length > 0 && parts[0].StartsWith('@') ? 1 : 0;
			if (parts.Length < first + 3 || parts[0].StartsWith('#'))
				continue;
			byte[] key;
			try {
				key = Convert.FromBase64String(parts[first + 2]);
			} catch (FormatException) {
				continue;
			}
			if (TypeOf(key) == parts[first + 1])
				yield return new(file, line, first == 1 ? parts[0] : null, parts[first], key);
		}
	}

	/// <summary>The type that a public key begins with, such as "ssh-ed25519".</summary>
	public static string? TypeOf(byte[] key)
	{
		if (key.Length < 4 || BinaryPrimitives.ReadInt32BigEndian(key) is var length && (length <= 0 || length > key.Length - 4))
			return null;
		return Encoding.ASCII.GetString(key, 4, length);
	}

	public static string NameOf(string host, int port) => port == 22 ? host.ToLowerInvariant() : $"[{host.ToLowerInvariant()}]:{port}";

	static bool IsMatch(string hosts, string name)
	{
		if (hosts.StartsWith('|')) {
			string[] parts = hosts.Split('|'); // |1|salt|hash
			try {
				return parts.Length == 4 && parts[1] == "1" && CryptographicOperations.FixedTimeEquals(HMACSHA1.HashData(Convert.FromBase64String(parts[2]), Encoding.UTF8.GetBytes(name)), Convert.FromBase64String(parts[3]));
			} catch (FormatException) {
				return false;
			}
		}
		bool isMatch = false;
		foreach (string pattern in hosts.Split(',')) {
			bool isNegative = pattern.StartsWith('!');
			// "[" and "]" have no meaning here, "\" is not in a name.
			if (!FileSystemName.MatchesSimpleExpression(pattern.AsSpan(isNegative ? 1 : 0), name, ignoreCase: true))
				continue;
			if (isNegative)
				return false;
			isMatch = true;
		}
		return isMatch;
	}

	IEnumerable<Entry> Find(string name) => files.SelectMany(Read).Where(e => IsMatch(e.Hosts, name));

	/// <summary>The types of the keys that are known for a server. It is asked for one of these first.</summary>
	public HashSet<string> TypesOf(string name) => Find(name).Where(e => e.Marker == null).Select(e => TypeOf(e.Key)!).ToHashSet();

	/// <param name="old">When the key has changed: the entry with the old one, of the same type if there is any.</param>
	public HostKeyState Check(string name, byte[] key, out Entry? old)
	{
		Entry[] all = [.. Find(name)];
		old = null;
		if (all.Any(e => e.Marker == "@revoked" && e.Key.AsSpan().SequenceEqual(key)))
			return HostKeyState.Revoked;
		Entry[] keys = [.. all.Where(e => e.Marker == null)];
		if (keys.Any(e => e.Key.AsSpan().SequenceEqual(key)))
			return HostKeyState.Known;
		old = keys.FirstOrDefault(e => TypeOf(e.Key) == TypeOf(key)) ?? keys.FirstOrDefault();
		return old == null ? HostKeyState.Unknown : HostKeyState.Changed;
	}

	static string KeyText(byte[] key) => $"{TypeOf(key)} {Convert.ToBase64String(key)}";

	public void Add(string name, byte[] key, bool isHashed)
	{
		if (files.Count == 0)
			return;
		if (isHashed) {
			byte[] salt = RandomNumberGenerator.GetBytes(20);
			name = $"|1|{Convert.ToBase64String(salt)}|{Convert.ToBase64String(HMACSHA1.HashData(salt, Encoding.UTF8.GetBytes(name)))}";
		}
		if (Path.GetDirectoryName(files[0]) is { Length: > 0 } folder && !Directory.Exists(folder)) {
			if (OperatingSystem.IsWindows())
				Directory.CreateDirectory(folder);
			else
				Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		}
		using var file = new FileStream(files[0], System.IO.FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
		bool isLineOpen = false;
		if (file.Length > 0) {
			file.Seek(-1, SeekOrigin.End);
			isLineOpen = file.ReadByte() != '\n';
		}
		file.Write(Encoding.UTF8.GetBytes($"{(isLineOpen ? "\n" : "")}{name} {KeyText(key)}\n"));
	}

	/// <summary>Puts the new key into the line of the old one.</summary>
	public static void Replace(Entry old, byte[] key)
	{
		string file = File.ResolveLinkTarget(old.File, returnFinalTarget: true)?.FullName ?? old.File;
		string[] lines = File.ReadAllLines(file);
		int line = Array.IndexOf(lines, old.Text);
		if (line < 0)
			return;
		lines[line] = $"{old.Hosts} {KeyText(key)}";
		string next = file + ".new";
		if (OperatingSystem.IsWindows())
			File.WriteAllText(next, string.Join('\n', lines) + "\n");
		else {
			using var to = new FileStream(next, new FileStreamOptions { Mode = System.IO.FileMode.Create, Access = FileAccess.Write, UnixCreateMode = File.GetUnixFileMode(file) });
			to.Write(Encoding.UTF8.GetBytes(string.Join('\n', lines) + "\n"));
		}
		File.Move(next, file, overwrite: true);
	}
}
