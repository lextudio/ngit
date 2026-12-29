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

	/// <summary>It says so before it changes or fetches anything.</summary>
	[Theory]
	[InlineData("--rebase")]
	[InlineData("--rebase=merges")]
	[InlineData("-r")]
	public void PullsWithoutRebase(string option)
	{
		workspace.Do("", "clone", Repository, "mine");
		workspace.Write("seed/theirs.txt", "theirs\n");
		workspace.DoInstalled("seed", "add", ".");
		workspace.DoInstalled("seed", "commit", "-qm", "Theirs");
		workspace.DoInstalled("seed", "push", "-q", "../server/r.git", "main");
		workspace.Write("mine/own.txt", "own\n");
		workspace.Do("mine", "add", "own.txt");
		workspace.Do("mine", "commit", "-m", "Own");
		workspace.Write("mine/own.txt", "changed\n");
		workspace.Write("mine/new.txt", "new\n");
		string before = State();
		var (code, text) = workspace.Run("mine", ["pull", "--no-edit", option]);
		Assert.Equal(1, code);
		Assert.Equal("error: the built-in git cannot do this: it has no rebase.\n", text);
		Assert.Equal(before, State());
		Assert.Equal("changed\n", workspace.Read("mine/own.txt"));

		string State() => workspace.DoInstalled("mine", "for-each-ref") + workspace.DoInstalled("mine", "status", "--porcelain=v2", "--branch") + workspace.DoInstalled("mine", "diff");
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
