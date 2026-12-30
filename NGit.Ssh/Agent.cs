using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text;
using Renci.SshNet;
using Renci.SshNet.Security;

namespace NGit.Transport.Sshnet;

/// <summary>The keys that an agent of OpenSSH holds. Each request has a connection of its own.</summary>
sealed class Agent(string address)
{
	const byte failure = 5, requestIdentities = 11, identities = 12, signRequest = 13, signResponse = 14;

	/// <param name="setting">IdentityAgent of the configuration: "none", a path, "SSH_AUTH_SOCK" or "$NAME".</param>
	public static Agent? Find(string? setting)
	{
		string? address = setting switch {
			null or "" or "SSH_AUTH_SOCK" => Environment.GetEnvironmentVariable("SSH_AUTH_SOCK"),
			"none" => null,
			['$', .. var name] => Environment.GetEnvironmentVariable(name),
			_ => setting,
		};
		if (string.IsNullOrEmpty(address) && setting != "none" && OperatingSystem.IsWindows())
			address = @"\\.\pipe\openssh-ssh-agent";
		return string.IsNullOrEmpty(address) ? null : new(address);
	}

	Stream Open()
	{
		const string pipes = @"\\.\pipe\";
		if (address.Replace('/', '\\') is var name && name.StartsWith(pipes, StringComparison.Ordinal)) {
			var pipe = new NamedPipeClientStream(".", name[pipes.Length..], PipeDirection.InOut);
			try {
				pipe.Connect(500);
				return pipe;
			} catch {
				pipe.Dispose();
				throw;
			}
		}
		var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
		try {
			socket.Connect(new UnixDomainSocketEndPoint(address));
			return new NetworkStream(socket, ownsSocket: true);
		} catch {
			socket.Dispose();
			throw;
		}
	}

	byte[] Ask(byte[] request, byte expected)
	{
		using Stream agent = Open();
		byte[] length = new byte[4];
		BinaryPrimitives.WriteInt32BigEndian(length, request.Length);
		agent.Write([.. length, .. request]);
		agent.Flush();
		agent.ReadExactly(length);
		int size = BinaryPrimitives.ReadInt32BigEndian(length);
		if (size is < 1 or > 1 << 24)
			throw new InvalidDataException("The answer of the SSH agent has no valid length.");
		byte[] answer = new byte[size];
		agent.ReadExactly(answer);
		return answer[0] == expected ? answer : throw new IOException(answer[0] == failure ? "The SSH agent refused the request." : $"The SSH agent gave the unexpected answer {answer[0]}.");
	}

	static byte[] Take(ref ReadOnlySpan<byte> from)
	{
		int length = BinaryPrimitives.ReadInt32BigEndian(from);
		byte[] taken = from.Slice(4, length).ToArray();
		from = from[(4 + length)..];
		return taken;
	}

	static byte[] Counted(byte[] bytes)
	{
		byte[] length = new byte[4];
		BinaryPrimitives.WriteInt32BigEndian(length, bytes.Length);
		return [.. length, .. bytes];
	}

	/// <summary>The keys; none if no agent answers.</summary>
	public IReadOnlyList<Identity> GetIdentities()
	{
		try {
			ReadOnlySpan<byte> answer = Ask([requestIdentities], identities).AsSpan(1);
			int count = BinaryPrimitives.ReadInt32BigEndian(answer);
			answer = answer[4..];
			var all = new List<Identity>();
			for (; count > 0; count--) {
				byte[] key = Take(ref answer);
				Take(ref answer); // The comment.
				all.Add(new(key, (algorithm, data) => Sign(key, algorithm, data)));
			}
			return all;
		} catch (Exception e) when (e is IOException or SocketException or TimeoutException or UnauthorizedAccessException or ArgumentException) {
			return [];
		}
	}

	byte[] Sign(byte[] key, string algorithm, byte[] data)
	{
		int flags = algorithm.StartsWith("rsa-sha2-256", StringComparison.Ordinal) ? 2 : algorithm.StartsWith("rsa-sha2-512", StringComparison.Ordinal) ? 4 : 0;
		ReadOnlySpan<byte> answer = Ask([signRequest, .. Counted(key), .. Counted(data), 0, 0, 0, (byte)flags], signResponse).AsSpan(1);
		return Take(ref answer);
	}
}

/// <summary>A key whose public half is known. The private one is needed only when the server takes the key.</summary>
/// <param name="sign">Gets the name of the algorithm and the data, and gives the signature of the SSH protocol.</param>
sealed class Identity(byte[] key, Func<string, byte[], byte[]> sign) : IPrivateKeySource
{
	public byte[] Key => key;

	public IReadOnlyCollection<HostAlgorithm> HostKeyAlgorithms { get; } = [.. NamesOf(KnownHosts.TypeOf(key) ?? "").Select(name => new Algorithm(name, key, sign))];

	/// <summary>An RSA key signs with one of two algorithms. The one with SHA-1 is not offered.</summary>
	static string[] NamesOf(string type) => type switch {
		"" => [],
		"ssh-rsa" => ["rsa-sha2-512", "rsa-sha2-256"],
		"ssh-rsa-cert-v01@openssh.com" => ["rsa-sha2-512-cert-v01@openssh.com", "rsa-sha2-256-cert-v01@openssh.com"],
		_ => [type],
	};

	sealed class Algorithm(string name, byte[] key, Func<string, byte[], byte[]> sign) : HostAlgorithm(name)
	{
		public override byte[] Data => key;
		public override byte[] Sign(byte[] data) => sign(Name, data);
		public override bool VerifySignature(byte[] data, byte[] signature) => throw new NotSupportedException();
	}
}
