using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using NGit.Api;
using NGit.Transport;
using NGit.Transport.Sshd;

namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>SSH of NGit with the sshd of the machine, which runs as the user of the tests and knows only keys that a test makes.</summary>
public sealed partial class SshTests : IDisposable
{
	// On Windows only where it was set up for this, as the workflow does: with bash of Git as the shell of the server, and the agent running.
	static readonly string? windows = OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("TEST_WINDOWS_SSHD") != null
		? Path.Combine(Environment.SystemDirectory, "OpenSSH") : null;
	static readonly string? sshd = OperatingSystem.IsWindows() ? windows == null ? null : Path.Combine(windows, "sshd.exe")
		: new[] { "/usr/sbin/sshd", "/usr/bin/sshd" }.FirstOrDefault(System.IO.File.Exists);

	readonly Workspace work = new();
	readonly List<Process> running = [];
	readonly Asker asker = new();
	readonly System.Collections.Concurrent.ConcurrentQueue<string> log = new();
	SshdSessionFactory? factory;
	int port;

	// What the client logs is shown when a test fails, with what the server logs.
	public SshTests() => Sharpen.LoggerFactory.Write = (level, name, text, error) => log.Enqueue($"{level} {name}: {text} {error}");

	public void Dispose()
	{
		Sharpen.LoggerFactory.Write = null!;
		ForgetSigning();
		bool failed = TestContext.Current.TestState?.Result == TestResult.Failed;
		SshSessionFactory.SetInstance(null);
		factory?.Close();
		foreach (Process process in running) {
			process.Kill(entireProcessTree: true);
			process.WaitForExit();
			process.Dispose();
		}
		if (failed) {
			string server = System.IO.File.Exists(At("sshd.log")) ? System.IO.File.ReadAllText(At("sshd.log")) : "";
			TestContext.Current.TestOutputHelper?.WriteLine($"client:\n{string.Join('\n', log.TakeLast(150))}\nserver:\n{server}");
		}
		work.Dispose();
	}

	// With forward slashes, which also Windows and its OpenSSH take.
	string At(string name) => Path.Combine(work.Root, name).Replace('\\', '/');

	/// <summary>The path in the address of a repository: a folder of Windows begins with its drive.</summary>
	string There(string name) => At(name) is var path && path.StartsWith('/') ? path : "/" + path;

	// A program of OpenSSH: on Windows the one of the system, not another one in the path.
	static string Tool(string name) => windows == null ? name : Path.Combine(windows, name + ".exe");

	static string RunTool(string name, params string[] arguments)
	{
		using Process process = Process.Start(new ProcessStartInfo(name, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true })!;
		process.StandardInput.Close();
		string text = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
		process.WaitForExit();
		Assert.True(process.ExitCode == 0, $"{name}: {text}");
		return text;
	}

	void MakeKey(string file, string passphrase = "", string type = "ed25519") => RunTool(Tool("ssh-keygen"), "-q", "-t", type, "-N", passphrase, "-C", "test", "-f", At(file));

	void Start(string name, params string[] arguments) => running.Add(Process.Start(new ProcessStartInfo(name, arguments) { RedirectStandardError = true, RedirectStandardOutput = true, RedirectStandardInput = true })!);

	static void WaitFor(Func<bool> isDone)
	{
		for (int i = 0; !isDone(); i++) {
			Assert.True(i < 100, "It did not start.");
			Thread.Sleep(100);
		}
	}

	/// <summary>A server that lets "key" in, the repositories "served" with a commit, and an SSH folder "ssh" for NGit.</summary>
	void MakeServer(string configuration = "")
	{
		Assert.SkipWhen(sshd == null, "There is no sshd.");
		work.Create("ssh");
		work.Write("ssh/known_hosts", ""); // Else JGit asks whether to make it.
		if (!System.IO.File.Exists(At("key.pub")))
			MakeKey("key");
		MakeKey("server");
		MakeKey("server-rsa", type: "rsa");
		using (var free = new TcpListener(IPAddress.Loopback, 0)) {
			free.Start();
			port = ((IPEndPoint)free.LocalEndpoint).Port;
		}
		// The server of Windows has no PAM, and its SFTP is a program. As a jump host it takes "localhost" for connected at
		// the first address, ::1, also when nothing listens there.
		string rest = windows == null ? "PidFile none\nUsePAM no\nSubsystem sftp internal-sftp\n" : "ListenAddress ::1\nSubsystem sftp sftp-server.exe\nLogLevel DEBUG1\n";
		work.Write("sshd_config", $"Port {port}\nListenAddress 127.0.0.1\nHostKey {At("server")}\nHostKey {At("server-rsa")}\nAuthorizedKeysFile {At("key.pub")}\nStrictModes no\nPasswordAuthentication no\nKbdInteractiveAuthentication no\n{rest}");
		work.Write("ssh/config", $"Host *\n\tIdentityAgent none\n{configuration}Host box\n\tHostName 127.0.0.1\n\tPort {port}\n\tIdentityFile {At("key")}\n");
		Start(sshd!, "-D", "-E", At("sshd.log"), "-f", At("sshd_config"));
		WaitFor(() => {
			try {
				using var client = new TcpClient();
				client.Connect(IPAddress.Loopback, port);
				return true;
			} catch (SocketException) {
				return false;
			}
		});
		work.Create("one");
		work.DoInstalled("one", "init", "-q");
		work.Write("one/a.txt", "one\n");
		work.DoInstalled("one", "add", ".");
		work.DoInstalled("one", "commit", "-q", "-m", "First");
		work.DoInstalled("", "clone", "-q", "--bare", "one", "served");
		SshSessionFactory.SetInstance(factory = new SshdSessionFactoryBuilder().SetHomeDirectory(new Sharpen.File(work.Root)).SetSshDirectory(new Sharpen.File(At("ssh"))).Build(null));
	}

	string Address => "ssh://box" + There("served");

	Git Clone(string address, string folder) => Git.CloneRepository().SetURI(address).SetDirectory(new Sharpen.File(At(folder))).SetCredentialsProvider(asker).Call();

	// JGit puts a line break before and after a new entry.
	string[] KnownHosts => [.. System.IO.File.ReadAllLines(At("ssh/known_hosts")).Where(l => l.Length > 0)];

	[Fact]
	public void A_clone_and_a_push_go_through_the_server()
	{
		MakeServer();
		using (Git git = Clone(Address, "two")) {
			Assert.Equal("one\n", work.Read("two/a.txt"));
			Assert.Contains("cannot be established", asker.Asked.Single());
			Assert.StartsWith($"[127.0.0.1]:{port} ", KnownHosts.Single());

			work.Write("two/big.txt", string.Concat(Enumerable.Range(0, 200_000).Select(i => $"line {i * 7919 % 100_003}\n")));
			work.DoInstalled("two", "add", ".");
			work.DoInstalled("two", "commit", "-q", "-m", "Second");
			git.Push().SetCredentialsProvider(asker).Call();
		}
		Assert.Equal(work.DoInstalled("two", "rev-parse", "HEAD"), work.DoInstalled("served", "rev-parse", "main"));
		Clone("box:" + At("served"), "three").Close(); // The short form of the address.
		Assert.Equal(work.Read("two/big.txt"), work.Read("three/big.txt"));
		Assert.Single(asker.Asked); // The server is known now.

		Exception failure = Assert.ThrowsAny<Exception>(() => Clone("ssh://box" + There("nothing"), "four"));
		Assert.Contains("nothing", failure.ToString());
	}

	[Fact]
	public void Another_key_of_the_server_stops_the_command()
	{
		MakeServer();
		MakeKey("other");
		string other = string.Join(' ', work.Read("other.pub").Split(' ').Take(2));
		work.Write("ssh/known_hosts", $"[127.0.0.1]:{port} {other}\n");
		asker.Answer = false;
		Assert.ThrowsAny<Exception>(() => Clone(Address, "two"));
		Assert.Contains("REMOTE HOST IDENTIFICATION HAS CHANGED", asker.Asked.Single());
		Assert.Contains(other, KnownHosts.Single());

		asker.Answer = true;
		Clone(Address, "three").Close();
		Assert.DoesNotContain(other, KnownHosts.Single());

		// An entry without a port is one of port 22 only, also with "*".
		work.Write("ssh/known_hosts", $"@revoked [127.0.0.1]:{port} {string.Join(' ', work.Read("server.pub").Split(' ').Take(2))}\n");
		asker.Asked.Clear();
		Assert.ThrowsAny<Exception>(() => Clone(Address, "four"));
		Assert.Contains("revoked", asker.Asked.Single());
	}

	[Theory]
	[InlineData("yes", false), InlineData("accept-new", true), InlineData("no", true)]
	public void The_configuration_says_who_is_trusted(string strictness, bool works)
	{
		MakeServer($"\tStrictHostKeyChecking {strictness}\n\tHashKnownHosts yes\n");
		if (works) {
			Clone(Address, "two").Close();
			Assert.StartsWith("|1|", KnownHosts.Single());
			Assert.Contains("found", RunTool(Tool("ssh-keygen"), "-F", $"[127.0.0.1]:{port}", "-f", At("ssh/known_hosts")));
			Clone(Address, "three").Close();
			Assert.Single(KnownHosts);
		} else
			Assert.ThrowsAny<Exception>(() => Clone(Address, "two"));
		Assert.Empty(asker.Asked);
	}

	[Fact]
	public void The_known_type_of_key_is_asked_for()
	{
		MakeServer("\tStrictHostKeyChecking yes\n");
		work.Write("ssh/known_hosts", $"other,[127.0.0.*]:{port},!nobody {work.Read("server-rsa.pub")}");
		Clone(Address, "two").Close();
	}

	[Fact]
	public void The_passphrase_of_a_key_is_asked_for()
	{
		MakeKey("key", "open sesame");
		MakeServer("\tStrictHostKeyChecking no\n");
		asker.Passwords = ["wrong", "open sesame"];
		Clone(Address, "two").Close();
		Assert.Equal(2, asker.Asked.Count);
		Assert.Contains("needs a passphrase", asker.Asked[0]);

		asker.Passwords = [];
		Assert.Contains("canceled", Assert.ThrowsAny<Exception>(() => Clone(Address, "three")).ToString());
		work.Write("key.pub", "");
	}

	[Theory]
	[InlineData("ed25519"), InlineData("rsa"), InlineData("ecdsa")]
	public void An_agent_signs(string type)
	{
		MakeKey("key", type: type);
		MakeServer("\tStrictHostKeyChecking no\n");
		// Windows has one agent, a service with a pipe, which is found without a word in the configuration.
		string identityAgent = "";
		if (windows == null) {
			string socket = Path.Combine(Path.GetTempPath(), $"ngit-{Environment.ProcessId}-{type}");
			Start("ssh-agent", "-D", "-a", socket);
			WaitFor(() => System.IO.File.Exists(socket));
			using (Process add = Process.Start(new ProcessStartInfo("ssh-add", ["-q", At("key")]) { Environment = { ["SSH_AUTH_SOCK"] = socket } })!) {
				add.WaitForExit();
				Assert.Equal(0, add.ExitCode);
			}
			identityAgent = $"\tIdentityAgent {socket}\n";
		} else
			RunTool(Tool("ssh-add"), "-q", At("key"));
		try {
			System.IO.File.Move(At("key"), At("away"));
			work.Write("ssh/config", $"Host box\n\tStrictHostKeyChecking no\n\tHostName 127.0.0.1\n\tPort {port}\n{identityAgent}\tIdentityFile {At("key")}\n\tIdentitiesOnly yes\n");
			Clone(Address, "two").Close();
			Assert.Empty(asker.Asked);
		} finally {
			if (windows != null)
				RunTool(Tool("ssh-add"), "-q", "-d", At("key.pub"));
		}
	}

	[Fact]
	public void A_jump_host_is_on_the_way()
	{
		MakeServer("\tStrictHostKeyChecking accept-new\n");
		work.Write("ssh/config", $"{work.Read("ssh/config")}Host far\n\tHostName localhost\n\tPort {port}\n\tIdentityFile {At("key")}\n\tProxyJump box\n");
		Clone("far:" + At("served"), "two").Close();
		Assert.Equal([$"[127.0.0.1]:{port}", $"[localhost]:{port}"], KnownHosts.Select(l => l.Split(' ', ',')[0])); // JGit also notes the address.
	}

	[Fact]
	public void Sftp_reads_and_writes_a_repository()
	{
		MakeServer("\tStrictHostKeyChecking no\n");
		// JGit takes the slash from before a drive, and SFTP then sees a relative path. So on Windows the folder is named from the home.
		string served = windows == null ? There("served")
			: "/~/" + Path.GetRelativePath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), At("served")).Replace('\\', '/');
		using Git git = Clone("sftp://box" + served, "two");
		Assert.Equal("one\n", work.Read("two/a.txt"));
		work.Write("two/b.txt", "two\n");
		git.Add().AddFilepattern(".").Call();
		git.Commit().SetMessage("Second").SetAuthor("Ada", "ada@example.com").SetCommitter("Ada", "ada@example.com").Call();
		git.Push().SetCredentialsProvider(asker).Call();
		Assert.Equal(work.DoInstalled("two", "rev-parse", "HEAD"), work.DoInstalled("served", "rev-parse", "main"));
		work.DoInstalled("served", "fsck", "--strict");
	}

	/// <summary>The user: says yes or no, and has some passwords.</summary>
	sealed class Asker : CredentialsProvider
	{
		public List<string> Asked { get; } = [];
		public bool Answer { get; set; } = true;
		public Queue<string>? PasswordsLeft { get; private set; }
		public string[] Passwords { set => PasswordsLeft = new(value); }

		public override bool IsInteractive() => true;
		public override bool Supports(params CredentialItem[] items) => true;

		public override bool Get(URIish uri, params CredentialItem[] items)
		{
			Asked.Add(string.Join('\n', items.Select(i => i.GetPromptText())));
			foreach (CredentialItem item in items) {
				if (item is CredentialItem.YesNoType yes)
					yes.SetValue(Answer);
				else if (item is CredentialItem.Password password) {
					if (PasswordsLeft == null || !PasswordsLeft.TryDequeue(out string? next))
						return false;
					password.SetValue(next.ToCharArray());
				}
			}
			return true;
		}
	}
}
