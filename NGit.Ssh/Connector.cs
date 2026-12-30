using System.Net.Sockets;
using System.Security.Cryptography;
using NGit.Errors;
using NGit.Internal.Transport.Ssh;
using Renci.SshNet;
using Renci.SshNet.Common;
using HostConfig = NGit.Transport.SshConfigStore.HostConfig;

namespace NGit.Transport.Sshnet;

/// <summary>Connects to one server, through others if the configuration names them, and asks what has to be asked.</summary>
/// <param name="timeout">Milliseconds; 0 for the usual time.</param>
sealed class Connector(OpenSshConfigFile configuration, string folder, string localUser, CredentialsProvider? provider, int timeout)
{
	const int maxHops = 10;
	static readonly TimeSpan usualTimeout = TimeSpan.FromSeconds(30);

	readonly HashSet<(string Name, string Key)> trusted = []; // Accepted for this session, or just stored.
	readonly Dictionary<string, PrivateKeyFile> unlocked = [];
	readonly Dictionary<string, string> passwords = [];

	/// <summary>A server with what the configuration says about it.</summary>
	/// <param name="Name">The server in known_hosts.</param>
	/// <param name="Uri">For questions and messages.</param>
	sealed record Target(string Host, int Port, string User, string? Password, string Name, URIish Uri, HostConfig Config)
	{
		public string? this[string key] => Config.GetValue(key);
	}

	Target Find(URIish uri)
	{
		HostConfig config = configuration.Lookup(uri.GetHost(), uri.GetPort(), uri.GetUser());
		string host = config.GetValue(SshConstants.HOST_NAME) is { Length: > 0 } name ? name : uri.GetHost();
		int port = uri.GetPort() > 0 ? uri.GetPort() : OpenSshConfigFile.Positive(config.GetValue(SshConstants.PORT)) is > 0 and var given ? given : SshConstants.SSH_DEFAULT_PORT;
		string user = uri.GetUser() is { Length: > 0 } inUri ? inUri : config.GetValue(SshConstants.USER) is { Length: > 0 } configured ? configured : localUser;
		string known = KnownHosts.NameOf(config.GetValue("HostKeyAlias") is { Length: > 0 } alias ? alias : host, port);
		return new(host, port, user, uri.GetPass(), known, new URIish().SetScheme(SshConstants.SSH_SCHEME).SetUser(user).SetHost(host).SetPort(port), config);
	}

	public SshSession Connect(URIish uri)
	{
		Target target = Find(uri);
		var session = new SshSession(() => Open(target, info => new SshClient(info)), () => Open(target, info => new SftpClient(info)));
		if (uri.GetScheme() != SshConstants.SFTP_SCHEME)
			session.Connect();
		return session;
	}

	// ---- the way to the server

	Connected<T> Open<T>(Target target, Func<ConnectionInfo, T> create) where T : BaseClient
	{
		string? jumps = target[SshConstants.PROXY_JUMP];
		string[] hops = jumps is null or "" or SshConstants.NONE ? [] : jumps.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
		if (hops.Length > maxHops)
			throw new TransportException(target.Uri, "too many jump hosts");
		var way = new Stack<IDisposable>();
		try {
			SshClient? last = null;
			foreach (string hop in hops) {
				// The configuration of a jump host counts, but not its own jump hosts: the list names all.
				last = Open(Find(ToUri(hop, target)), info => new SshClient(info), last, way);
				way.Push(last);
			}
			return new(Open(target, create, last, way), way);
		} catch {
			Close(way);
			throw;
		}
	}

	static URIish ToUri(string hop, Target target)
	{
		try {
			var uri = new URIish(hop.Contains("://", StringComparison.Ordinal) ? hop : $"{SshConstants.SSH_SCHEME}://{hop}");
			if (uri.GetScheme() == SshConstants.SSH_SCHEME && uri.GetPath() is null or "" or "/")
				return uri;
		} catch (Sharpen.URISyntaxException) {
			// Told below.
		}
		throw new TransportException(target.Uri, $"\"{hop}\" is not a valid jump host");
	}

	/// <summary>The last client first: each one needs those under it.</summary>
	public static void Close(Stack<IDisposable> way)
	{
		while (way.TryPop(out IDisposable? one)) {
			try {
				one.Dispose();
			} catch (Exception e) when (e is SshException or SocketException or ObjectDisposedException) {
				// It is closed.
			}
		}
	}

	T Open<T>(Target target, Func<ConnectionInfo, T> create, SshClient? through, Stack<IDisposable> way) where T : BaseClient
	{
		(string host, int port) = (target.Host, target.Port);
		if (through != null) {
			var forward = new ForwardedPortLocal("127.0.0.1", 0, target.Host, (uint)target.Port);
			through.AddForwardedPort(forward);
			forward.Start();
			way.Push(forward);
			(host, port) = ("127.0.0.1", (int)forward.BoundPort);
		}
		var hosts = new KnownHosts(target.Config.GetValues(SshConstants.USER_KNOWN_HOSTS_FILE) is { } files && !files.IsEmpty() ? files.ToArray(Array.Empty<string>()) : [Path.Combine(folder, SshConstants.KNOWN_HOSTS), Path.Combine(folder, SshConstants.KNOWN_HOSTS + "2")]);
		while (true) {
			byte[]? refused = null;
			ConnectionInfo info = Describe(target, host, port, hosts);
			T client = create(info);
			// Nobody is asked while the server waits: the connection ends, and there is a new one after a "yes".
			client.HostKeyReceived += (_, e) => {
				e.CanTrust = IsTrusted(target, hosts, e.HostKey);
				refused = e.CanTrust ? null : e.HostKey;
			};
			try {
				client.Connect();
				if (info.Timeout < usualTimeout)
					info.Timeout = usualTimeout; // A short time was meant for connecting only.
				return client;
			} catch (Exception e) {
				client.Dispose();
				if (refused != null) {
					AskForTrust(target, hosts, refused);
					continue;
				}
				if (Translate(target, e) is { } told)
					throw told;
				throw;
			}
		}
	}

	static TransportException? Translate(Target target, Exception e) => e switch {
		SshAuthenticationException => new(target.Uri, $"Cannot log in at {target.Host}:{target.Port}: {e.Message}", e),
		SshException or SocketException or CryptographicException => new(target.Uri, e.Message, e),
		_ => null,
	};

	ConnectionInfo Describe(Target target, string host, int port, KnownHosts hosts)
	{
		var methods = new List<AuthenticationMethod>();
		string preferred = target[SshConstants.PREFERRED_AUTHENTICATIONS] is { Length: > 0 } names ? names : "publickey,keyboard-interactive,password";
		foreach (string name in preferred.Split(',', StringSplitOptions.TrimEntries)) {
			if (Method(target, name) is { } method)
				methods.Add(method);
		}
		if (methods.Count == 0)
			methods.Add(new NoneAuthenticationMethod(target.User));
		var info = new ConnectionInfo(host, port, target.User, [.. methods]);
		int seconds = OpenSshConfigFile.TimeSpec(target[SshConstants.CONNECT_TIMEOUT]);
		if (seconds > 0 || timeout > 0)
			info.Timeout = seconds > 0 ? TimeSpan.FromSeconds(seconds) : TimeSpan.FromMilliseconds(timeout);

		// First the types that are known, or a server with several keys would seem to have changed. Certificates of servers are not supported.
		HashSet<string> known = hosts.TypesOf(target.Name);
		var algorithms = info.HostKeyAlgorithms.Where(a => !a.Key.Contains("-cert-", StringComparison.Ordinal)).OrderBy(a => known.Contains(a.Key.StartsWith("rsa-", StringComparison.Ordinal) ? "ssh-rsa" : a.Key) ? 0 : 1).ToArray();
		info.HostKeyAlgorithms.Clear();
		foreach (var (name, make) in algorithms)
			info.HostKeyAlgorithms.Add(name, make);
		return info;
	}

	// ---- the key of the server

	enum Strictness { Ask, Known, New, Any }

	static Strictness StrictnessOf(Target target) => target[SshConstants.STRICT_HOST_KEY_CHECKING]?.ToLowerInvariant() switch {
		"yes" or "true" or "on" => Strictness.Known,
		"no" or "false" or "off" => Strictness.Any,
		"accept-new" => Strictness.New,
		_ => Strictness.Ask,
	};

	bool IsTrusted(Target target, KnownHosts hosts, byte[] key)
	{
		HostKeyState state = hosts.Check(target.Name, key, out _);
		Strictness strictness = StrictnessOf(target);
		if (state is HostKeyState.Known or HostKeyState.Revoked)
			return state == HostKeyState.Known;
		if (trusted.Contains((target.Name, Convert.ToBase64String(key))) || state == HostKeyState.Changed && strictness == Strictness.Any)
			return true;
		if (state == HostKeyState.Unknown && strictness is Strictness.New or Strictness.Any) {
			Keep(() => hosts.Add(target.Name, key, IsHashed(target)));
			trusted.Add((target.Name, Convert.ToBase64String(key)));
			return true;
		}
		return false;
	}

	static bool IsHashed(Target target) => OpenSshConfigFile.Flag(target["HashKnownHosts"]);

	/// <summary>A file that cannot be written does not stop the command.</summary>
	static void Keep(Action write)
	{
		try {
			write();
		} catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
			Sharpen.LoggerFactory.GetLogger(typeof(Connector)).Warn("The known hosts were not written", e);
		}
	}

	static string Fingerprint(byte[] key) => $"{KnownHosts.TypeOf(key)} SHA256:{Convert.ToBase64String(SHA256.HashData(key)).TrimEnd('=')}";

	/// <summary>Returns if the user takes the key.</summary>
	void AskForTrust(Target target, KnownHosts hosts, byte[] key)
	{
		HostKeyState state = hosts.Check(target.Name, key, out KnownHosts.Entry? old);
		if (state == HostKeyState.Revoked)
			throw new TransportException(target.Uri, $"The key of the server is marked as revoked in the known hosts: {Fingerprint(key)}");
		var messages = new List<string>();
		if (old != null)
			messages.AddRange(["WARNING: REMOTE HOST IDENTIFICATION HAS CHANGED!", "Somebody could be reading what you send, or the server has a new key.", $"The known key of {target.Name}: {Fingerprint(old.Key)}", $"The key that it sent: {Fingerprint(key)}"]);
		else
			messages.AddRange([$"The authenticity of host '{target.Name}' cannot be established.", $"Its key is {Fingerprint(key)}"]);
		if (Asker(target) is { } asker && StrictnessOf(target) == Strictness.Ask) {
			CredentialItem[] texts = [.. messages.Select(m => new CredentialItem.InformationalMessage(m))];
			var accept = new CredentialItem.YesNoType(old == null ? "Accept and store this key, and continue connecting?" : "Accept this key and continue connecting all the same?");
			var store = new CredentialItem.YesNoType("If so, also store the new key?");
			CredentialItem[] items = old == null ? [.. texts, accept] : [.. texts, accept, store];
			if (asker.Supports(items) && asker.Get(target.Uri, items) && accept.GetValue()) {
				trusted.Add((target.Name, Convert.ToBase64String(key)));
				if (old == null)
					Keep(() => hosts.Add(target.Name, key, IsHashed(target)));
				else if (store.GetValue())
					Keep(() => KnownHosts.Replace(old, key));
				return;
			}
		}
		throw new TransportException(target.Uri, string.Join('\n', messages));
	}

	// ---- the user

	CredentialsProvider? Asker(Target target) => OpenSshConfigFile.Flag(target[SshConstants.BATCH_MODE]) ? null : provider;

	static int TriesOf(Target target) => OpenSshConfigFile.Positive(target[SshConstants.NUMBER_OF_PASSWORD_PROMPTS]) is > 0 and var tries ? tries : 3;

	AuthenticationMethod? Method(Target target, string name)
	{
		CredentialsProvider? asker = Asker(target);
		switch (name) {
			case "publickey":
				IPrivateKeySource[] keys = [.. Identities(target)];
				return keys.Length == 0 ? null : new PrivateKeyAuthenticationMethod(target.User, keys);
			case "password" when target.Password != null || asker != null:
				return new Repeated(name, target.User, TriesOf(target), isAgain => PasswordOf(target, asker, isAgain) is { } password ? new PasswordAuthenticationMethod(target.User, password) : null);
			case "keyboard-interactive" when asker != null:
				return new Repeated(name, target.User, TriesOf(target), _ => {
					var method = new KeyboardInteractiveAuthenticationMethod(target.User);
					method.AuthenticationPrompt += (_, e) => Answer(target, asker, e);
					return method;
				});
			default:
				return null;
		}
	}

	string? PasswordOf(Target target, CredentialsProvider? asker, bool isAgain)
	{
		if (!isAgain && (target.Password ?? passwords.GetValueOrDefault(target.Name)) is { } known)
			return known;
		if (asker == null)
			return null;
		var item = new CredentialItem.Password();
		Ask(asker, target.Uri, item);
		return passwords[target.Name] = Take(item);
	}

	static void Answer(Target target, CredentialsProvider asker, AuthenticationPromptEventArgs e)
	{
		if (e.Prompts.Count == 0)
			return;
		CredentialItem.CharArrayType[] answers = [.. e.Prompts.Select(p => p.IsEchoed ? new CredentialItem.CharArrayType(p.Request, false) : new CredentialItem.Password(p.Request))];
		CredentialItem[] texts = string.IsNullOrEmpty(e.Instruction) ? [] : [new CredentialItem.InformationalMessage(e.Instruction)];
		Ask(asker, target.Uri, [.. texts, .. answers]);
		foreach (var (prompt, answer) in e.Prompts.Zip(answers))
			prompt.Response = Take(answer);
	}

	static void Ask(CredentialsProvider asker, URIish uri, params CredentialItem[] items)
	{
		if (!asker.Supports(items) || !asker.Get(uri, items))
			throw new SshAuthenticationException("SSH authentication canceled: no password given");
	}

	static string Take(CredentialItem.CharArrayType item)
	{
		string text = new(item.GetValue() ?? []);
		item.Clear();
		return text;
	}

	/// <summary>A method that needs an answer only when its turn comes, and is tried again after a wrong one.</summary>
	sealed class Repeated(string name, string user, int tries, Func<bool, AuthenticationMethod?> create) : AuthenticationMethod(user)
	{
		public override string Name => name;

		public override AuthenticationResult Authenticate(Session session)
		{
			TimeSpan usual = session.ConnectionInfo.Timeout;
			session.ConnectionInfo.Timeout = Timeout.InfiniteTimeSpan; // The user may need longer.
			try {
				for (int i = 0; i < tries && create(i > 0) is { } next; i++) {
					using AuthenticationMethod method = next;
					AuthenticationResult result = method.Authenticate(session);
					AllowedAuthentications = method.AllowedAuthentications;
					if (result != AuthenticationResult.Failure)
						return result;
				}
				return AuthenticationResult.Failure;
			} finally {
				session.ConnectionInfo.Timeout = usual;
			}
		}
	}

	// ---- keys of the user

	IEnumerable<IPrivateKeySource> Identities(Target target)
	{
		bool isNamed = target.Config.GetValues(SshConstants.IDENTITY_FILE) is { } named && !named.IsEmpty();
		string[] files = isNamed ? target.Config.GetValues(SshConstants.IDENTITY_FILE).ToArray(Array.Empty<string>()) : [.. new[] { SshConstants.ID_RSA, SshConstants.ID_ECDSA, SshConstants.ID_ED25519 }.Select(f => Path.Combine(folder, f))];
		Identity[] held = [.. Agent.Find(target[SshConstants.IDENTITY_AGENT])?.GetIdentities() ?? []];
		Identity[] own = [.. files.Select(f => Identify(target, f, held)).OfType<Identity>()];
		if (OpenSshConfigFile.Flag(target[SshConstants.IDENTITIES_ONLY]))
			held = [.. held.Where(h => own.Any(o => o.Key.AsSpan().SequenceEqual(h.Key)))];
		// A key that is on a device ("sk-") signs through the agent only.
		return held.Concat(own.Where(o => !KnownHosts.TypeOf(o.Key)!.StartsWith("sk-", StringComparison.Ordinal) && !held.Any(h => h.Key.AsSpan().SequenceEqual(o.Key))));
	}

	/// <summary>The key of a file. Its passphrase is asked for when the server takes the key, or now if only the private key is there.</summary>
	Identity? Identify(Target target, string file, Identity[] held)
	{
		if (!File.Exists(file))
			// The file may name a key of the agent.
			return KeyFiles.ReadPublic(file + ".pub") is { } named && held.Any(h => h.Key.AsSpan().SequenceEqual(named)) ? new(named, (_, _) => throw new SshAuthenticationException($"There is no file {file}")) : null;
		try {
			byte[]? key = KeyFiles.PublicOf(file);
			if (key == null)
				key = Unlock(target, file).HostKeyAlgorithms.First().Data;
			return new(key, (name, data) => (Unlock(target, file).HostKeyAlgorithms.FirstOrDefault(a => a.Name == name) ?? throw new SshAuthenticationException($"{file} cannot sign with {name}")).Sign(data));
		} catch (Exception e) when (e is IOException or UnauthorizedAccessException or SshException and not SshAuthenticationException or System.NotSupportedException or CryptographicException) {
			Sharpen.LoggerFactory.GetLogger(typeof(Connector)).Warn($"The key {file} is not used", e);
			return null;
		}
	}

	PrivateKeyFile Unlock(Target target, string file)
	{
		if (unlocked.TryGetValue(file, out PrivateKeyFile? known))
			return known;
		try {
			return unlocked[file] = new(file);
		} catch (SshPassPhraseNullOrEmptyException) when (Asker(target) != null) {
			// It has a passphrase.
		}
		for (int i = 1; ; i++) {
			var item = new CredentialItem.Password("Passphrase");
			Ask(Asker(target)!, new URIish().SetPath(file), new CredentialItem.InformationalMessage(i == 1 ? $"'{file}' needs a passphrase to be read." : $"'{file}' could not be read. Enter the passphrase again."), item);
			try {
				return unlocked[file] = new(file, Take(item));
			} catch (Exception e) when (e is SshException or CryptographicException or ArgumentException) {
				if (i >= TriesOf(target))
					throw new SshAuthenticationException($"The passphrase of {file} is wrong", e);
			}
		}
	}
}

/// <summary>A client, and what it is connected through.</summary>
sealed class Connected<T>(T client, Stack<IDisposable> way) : IDisposable where T : BaseClient
{
	public T Client => client;

	public void Dispose()
	{
		way.Push(client);
		Connector.Close(way);
	}
}
