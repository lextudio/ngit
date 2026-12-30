using System.Net;

namespace LeXtudio.EmbeddedGit.Tests;

public sealed class RemoteTests : IDisposable
{
	readonly Workspace workspace = new();
	readonly Server server;

	public RemoteTests()
	{
		workspace.Create("server");
		server = new(Path.Combine(workspace.Root, "server"));
		workspace.DoInstalled("server", "init", "-q", "--bare", "r.git");
		workspace.DoInstalled("", "init", "-q", "seed");
		for (int i = 0; i < 300; i++)
			workspace.Write($"seed/{i % 7}/{i}.txt", $"file {i}\n");
		workspace.DoInstalled("seed", "add", ".");
		workspace.DoInstalled("seed", "commit", "-qm", "Seed");
		workspace.DoInstalled("seed", "push", "-q", "../server/r.git", "main");
	}

	string Repository => server.Address + "r.git";

	public void Dispose()
	{
		server.Dispose();
		workspace.Dispose();
	}

	[Fact]
	public void ClonesPushesAndPulls()
	{
		var phases = new HashSet<string>();
		var (code, text) = workspace.Run("", ["clone", Repository, "mine"], new() { Progress = progress => phases.Add($"{progress.Name} {progress.Phase}") });
		Assert.True(code == 0, text);
		Assert.Contains("mine", text);
		Assert.Contains("r receive", phases);
		Assert.Contains("r files", phases);
		Assert.Equal("", workspace.DoInstalled("mine", "status", "--porcelain"));

		workspace.Write("mine/new.txt", "mine\n");
		workspace.Do("mine", "add", "new.txt");
		workspace.Do("mine", "commit", "-m", "Mine");
		workspace.Do("mine", "push");
		workspace.DoInstalled("seed", "pull", "-q", "../server/r.git", "main");
		Assert.Equal("mine\n", workspace.Read("seed/new.txt"));

		workspace.Write("seed/theirs.txt", "theirs\n");
		workspace.DoInstalled("seed", "add", ".");
		workspace.DoInstalled("seed", "commit", "-qm", "Theirs");
		workspace.DoInstalled("seed", "push", "-q", "../server/r.git", "main");
		workspace.Write("mine/again.txt", "again\n");
		workspace.Do("mine", "add", "again.txt");
		workspace.Do("mine", "commit", "-m", "Again");
		(code, text) = workspace.Run("mine", ["push"]);
		Assert.Equal(1, code);
		Assert.Contains("[rejected]", text);
		workspace.Do("mine", "pull");
		workspace.Do("mine", "push");
		Assert.Equal("theirs\n", workspace.Read("mine/theirs.txt"));
		workspace.DoInstalled("mine", "fsck", "--strict");
		Assert.Equal("5", workspace.DoInstalled("server/r.git", "rev-list", "--count", "main").Trim());
	}

	/// <summary>A clone with a commit of its own, and a new one at the server.</summary>
	void Diverge()
	{
		workspace.Do("", "clone", Repository, "mine");
		PushTheirs("theirs");
		Commit("mine", "own");
	}

	void PushTheirs(string name, params string[] options)
	{
		Commit("seed", name);
		workspace.DoInstalled("seed", ["push", "-q", .. options, "../server/r.git", "main"]);
	}

	void Commit(string folder, string name)
	{
		workspace.Write($"{folder}/{name}.txt", name + "\n");
		workspace.DoInstalled(folder, "add", ".");
		workspace.DoInstalled(folder, "commit", "-qm", name);
	}

	string Subjects() => workspace.DoInstalled("mine", "log", "--format=%s").Replace('\n', ' ');

	[Theory]
	[InlineData("--rebase", null)]
	[InlineData("-r", null)]
	[InlineData("--rebase=true", "false")]
	[InlineData(null, "true")]
	public void PullsWithRebase(string? option, string? setting)
	{
		Diverge();
		if (setting != null)
			workspace.DoInstalled("mine", "config", "pull.rebase", setting);
		string[] command = ["pull", "--no-edit", .. option != null ? (string[])[option] : []];
		workspace.Write("mine/own.txt", "changed\n");
		var (code, text) = workspace.Run("mine", command);
		Assert.Equal(128, code);
		Assert.Equal("error: cannot pull with rebase: You have unstaged changes.\nerror: Please commit or stash them.\n", text);
		text = workspace.Do("mine", [.. command, "--autostash"]);
		Assert.Contains("Successfully rebased and updated refs/heads/main.\n", text);
		Assert.Equal("own theirs Seed ", Subjects());
		Assert.Equal("changed\n", workspace.Read("mine/own.txt"));
		workspace.DoInstalled("mine", "checkout", "-q", ".");
		Assert.Contains("Current branch main is up to date.\n", workspace.Do("mine", command));
		PushTheirs("more");
		workspace.DoInstalled("mine", "reset", "-q", "--hard", "origin/main");
		Assert.Contains("Fast-forward\n", workspace.Do("mine", command));
		Assert.Equal("more theirs Seed ", Subjects());
	}

	[Theory]
	[InlineData("--rebase=merges", "it has no rebase with 'merges'")]
	[InlineData("--no-rebase", null)]
	[InlineData("--rebase=false", null)]
	public void PullsWithoutRebase(string option, string? message)
	{
		Diverge();
		workspace.DoInstalled("mine", "config", "pull.rebase", "true");
		string before = workspace.DoInstalled("mine", "for-each-ref");
		var (code, text) = workspace.Run("mine", ["pull", "--no-edit", option]);
		if (message == null) {
			Assert.Equal(0, code);
			Assert.StartsWith("Merge branch 'main' of ", Subjects());
			return;
		}
		Assert.Equal(1, code);
		Assert.Contains(message, text);
		Assert.Equal(before, workspace.DoInstalled("mine", "for-each-ref")); // It says so before it fetches.
	}

	/// <summary>What the server has thrown away does not come back, though the branch here still has it.</summary>
	[Fact]
	public void FollowsARewrittenBranch()
	{
		PushTheirs("old");
		workspace.Do("", "clone", Repository, "mine");
		Commit("mine", "own");
		workspace.DoInstalled("seed", "reset", "-q", "--hard", "HEAD~1");
		PushTheirs("new", "--force");
		workspace.Do("mine", "pull", "--rebase");
		Assert.Equal("own new Seed ", Subjects());
		workspace.DoInstalled("seed", "reset", "-q", "--hard", "HEAD~1");
		PushTheirs("newer", "--force");
		workspace.Do("mine", "fetch");
		workspace.Do("mine", "rebase");
		Assert.Equal("own newer Seed ", Subjects());
	}

	[Fact]
	public void GetsSubmodules()
	{
		workspace.DoInstalled("seed", "init", "-q", "--bare", "../server/part.git");
		workspace.DoInstalled("seed", "push", "-q", "../server/part.git", "main");
		workspace.DoInstalled("seed", "-c", "protocol.file.allow=always", "submodule", "add", "-q", server.Address + "part.git", "part");
		workspace.DoInstalled("seed", "commit", "-qm", "With a part");
		workspace.DoInstalled("seed", "push", "-q", "../server/r.git", "main");
		workspace.Do("", "clone", "--recurse-submodules", Repository, "mine");
		Assert.Equal("file 8\n", workspace.Read("mine/part/1/8.txt"));
		Assert.Equal("", workspace.DoInstalled("mine", "status", "--porcelain"));
	}

	[Fact]
	public void FollowsARenamedRepository()
	{
		server.Renamed["old.git"] = "r.git";
		workspace.Do("", "clone", server.Address + "old.git", "mine");
		workspace.Write("mine/new.txt", "mine\n");
		workspace.Do("mine", "add", "new.txt");
		workspace.Do("mine", "commit", "-m", "Mine");
		workspace.Do("mine", "push");
		Assert.Equal("2", workspace.DoInstalled("server/r.git", "rev-list", "--count", "main").Trim());
	}

	[Fact]
	public void SignsIn()
	{
		server.Password = "secret";
		var (code, text) = workspace.Run("", ["clone", Repository, "mine"]);
		Assert.NotEqual(0, code);
		Assert.Contains("127.0.0.1 does not let you do this", text);
		int asked = 0;
		(code, text) = workspace.Run("", ["clone", Repository, "mine"], new() { GetCredential = _ => { asked++; return new("ada", "secret"); } });
		Assert.True(code == 0, text);
		Assert.Equal(1, asked);
		Assert.DoesNotContain("secret", workspace.Read("mine/.git/config"));
	}

	[Fact]
	public void EndsWhenCancelled()
	{
		using var source = new CancellationTokenSource();
		Assert.ThrowsAny<OperationCanceledException>(() => workspace.Run("", ["clone", Repository, "mine"], new() { Progress = _ => source.Cancel() }, cancellationToken: source.Token));
		workspace.Do("", "clone", Repository, "again");
	}

	[Fact]
	public void GivesTheHostsOwnException()
	{
		Assert.Throws<InvalidOperationException>(() => workspace.Run("", ["clone", Repository, "mine"], new() { Progress = _ => throw new InvalidOperationException() }));
	}
}
