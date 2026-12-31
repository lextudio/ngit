using NGit;
using NGit.Api;
using NGit.Gitrepo;
using NGit.Internal.Diffmergetool;
using NGit.Internal.Storage.Dfs;
using NGit.Revplot;
using NGit.Storage.File;
using NGit.Transport;
using NGit.Transport.Resolver;
using Sharpen;
using Path = System.IO.Path;

namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>Parts of NGit that no command uses: the daemon, repositories in memory, manifests, the graph of the history, tools of the user.</summary>
public sealed class LibraryTests : IDisposable
{
	readonly Workspace work = new();

	public void Dispose() => work.Dispose();

	/// <summary>A repository "one" with a side branch that was merged.</summary>
	void MakeHistory()
	{
		work.Create("one");
		work.DoInstalled("one", "init", "-q");
		string[][] steps = [["commit", "-m", "First"], ["checkout", "-b", "side"], ["commit", "-m", "Side"], ["checkout", "main"], ["commit", "-m", "Main"], ["merge", "--no-ff", "-m", "Together", "side"]];
		int day = 1;
		foreach (string[] step in steps) {
			if (step[0] == "commit") {
				work.Write($"one/{step[2]}.txt", step[2] + "\n");
				work.DoInstalled("one", "add", ".");
			}
			var (code, text) = work.RunInstalled("one", step, date: $"2026-01-0{day++}T12:00:00Z");
			Assert.True(code == 0, text);
		}
	}

	static Daemon Serve(IRepositoryResolver<DaemonClient> resolver, out string address)
	{
		var daemon = new Daemon(new InetSocketAddress("127.0.0.1", 0));
		daemon.SetRepositoryResolver(resolver);
		daemon.Start();
		address = $"git://127.0.0.1:{daemon.Address.GetPort()}/";
		return daemon;
	}

	// Over git://, the send-pack of Git for Windows never ends with the side band: a limitation it documents under "sendpack.sideband".
	static readonly string[] push = OperatingSystem.IsWindows() ? ["-c", "sendpack.sideband=false", "push", "-q"] : ["push", "-q"];

	NGit.Repository Open(string folder) => new FileRepositoryBuilder().SetWorkTree(new Sharpen.File(Path.Combine(work.Root, folder))).Build();

	/// <summary>The message is made from the name that JGit gives the result, not from the one of C#.</summary>
	[Fact]
	public void A_locked_reference_is_named_in_words()
	{
		MakeHistory();
		work.Write("one/.git/refs/heads/held.lock", "");
		var (code, text) = work.Run("one", ["branch", "held"]);
		Assert.Equal(128, code);
		Assert.Contains("fatal: cannot change 'refs/heads/held': lock failure", text);
	}

	[Fact]
	public void An_event_of_the_configuration_is_added_and_removed()
	{
		MakeHistory();
		var config = Open("one").GetConfig();
		int changes = 0;
		System.Action<NGit.Events.ConfigChangedEvent> counting = _ => changes++;
		config.ConfigChanged += counting;
		config.SetString("alias", null, "st", "status");
		config.Save();
		config.ConfigChanged -= counting;
		config.SetString("alias", null, "co", "checkout");
		config.Save();
		Assert.Equal(1, changes);
	}

	[Fact]
	public void An_object_type_is_taken_as_an_enum()
	{
		MakeHistory();
		using var inserter = Open("one").NewObjectInserter();
		byte[] data = "text\n"u8.ToArray();
		Assert.Equal(inserter.IdFor(NGit.Constants.ObjBlob, data), inserter.IdFor(NGit.GitObjectType.Blob, data));
		Assert.Equal((int)NGit.GitObjectType.Commit, NGit.Constants.ObjCommit);
	}

	[Fact]
	public void The_installed_git_works_with_the_daemon()
	{
		MakeHistory();
		work.DoInstalled("", "clone", "-q", "--bare", "one", "served/one.git");
		Daemon daemon = Serve(new FileResolver<DaemonClient>(new Sharpen.File(Path.Combine(work.Root, "served")), true), out string address);
		address += "one.git";
		try {
			Assert.Equal(work.DoInstalled("", "ls-remote", "served/one.git"), work.DoInstalled("", "ls-remote", address));
			work.DoInstalled("", "clone", "-q", address, "two");
			Assert.Equal(work.DoInstalled("one", "log", "--graph", "--format=%H %s"), work.DoInstalled("two", "log", "--graph", "--format=%H %s"));
			Git.CloneRepository().SetURI(address).SetDirectory(new Sharpen.File(Path.Combine(work.Root, "three"))).Call().Close();
			Assert.Equal(work.DoInstalled("one", "rev-parse", "HEAD"), work.DoInstalled("three", "rev-parse", "HEAD"));

			work.DoInstalled("two", "commit", "-q", "--allow-empty", "-m", "From two");
			Assert.NotEqual(0, work.RunInstalled("two", push).Code); // Off, as in the daemon of git.
			work.DoInstalled("served/one.git", "config", "daemon.receivepack", "true");
			work.DoInstalled("two", push);
			Assert.Equal(work.DoInstalled("two", "rev-parse", "HEAD"), work.DoInstalled("served/one.git", "rev-parse", "main"));
		} finally {
			daemon.StopAndWait();
		}
	}

	[Fact]
	public void A_repository_in_memory_takes_and_gives_a_history()
	{
		MakeHistory();
		using var memory = new InMemoryRepository(new DfsRepositoryDescription("memory"));
		Daemon daemon = Serve(new RepositoryResolverLambda<DaemonClient>((_, _) => {
			memory.IncrementOpen();
			return memory;
		}), out string address);
		try {
			daemon.GetService("git-receive-pack").IsEnabled = true;
			work.DoInstalled("one", [.. push, address + "memory", "main", "side"]);
			new Git(memory).Gc().Call();
			FsckErrors(new DfsFsck(memory), 0);
			work.DoInstalled("", "clone", "-q", "--mirror", address + "memory", "back");
		} finally {
			daemon.StopAndWait();
		}
		Assert.Equal(work.DoInstalled("one", "for-each-ref"), work.DoInstalled("back", "for-each-ref"));
		work.DoInstalled("back", "fsck", "--strict");
	}

	[Fact]
	public void Fsck_finds_a_broken_commit()
	{
		using var memory = new InMemoryRepository(new DfsRepositoryDescription("memory"));
		using (NGit.ObjectInserter inserter = memory.NewObjectInserter()) {
			inserter.Insert(NGit.Constants.ObjCommit, System.Text.Encoding.UTF8.GetBytes("tree nothing\n"));
			inserter.Flush();
		}
		FsckErrors(new DfsFsck(memory), 1);
	}

	static void FsckErrors(DfsFsck fsck, int broken)
	{
		var errors = fsck.Check(null);
		Assert.Equal(broken, errors.CorruptObjects.Size());
		Assert.Equal(0, errors.MissingObjects.Size());
		Assert.Equal(0, errors.CorruptIndices.Size());
	}

	[Fact]
	public void A_manifest_of_repo_becomes_submodules()
	{
		MakeHistory();
		work.DoInstalled("", "clone", "-q", "--bare", "one", "all/one.git");
		work.DoInstalled("", "init", "-q", "--bare", "super");
		string all = new Uri(Path.Combine(work.Root, "all") + "/").AbsoluteUri;
		string manifest = $"""
			<?xml version="1.0" encoding="UTF-8"?>
			<manifest>
				<remote name="here" fetch="{all}" />
				<default revision="main" remote="here" />
				<project path="parts/one" name="one.git" groups="a" />
				<project path="parts/two" name="two.git" groups="notdefault" />
			</manifest>
			""";
		using (NGit.Repository super = new FileRepositoryBuilder().SetGitDir(new Sharpen.File(Path.Combine(work.Root, "super"))).Build())
			new RepoCommand(super).SetInputStream(new ByteArrayInputStream(System.Text.Encoding.UTF8.GetBytes(manifest))).SetURI(all).SetTargetBranch("main").Call();
		Assert.Contains(work.DoInstalled("one", "rev-parse", "HEAD").Trim() + "\tparts/one", work.DoInstalled("super", "ls-tree", "-r", "main"));
		Assert.Equal("parts/one\n", work.DoInstalled("super", "config", "--blob", "main:.gitmodules", "submodule.one.git.path"));
		Assert.DoesNotContain("two", work.DoInstalled("super", "ls-tree", "-r", "main"));
	}

	[Fact]
	public void The_graph_puts_the_side_branch_into_a_second_lane()
	{
		MakeHistory();
		using NGit.Repository one = Open("one");
		using var walk = new PlotWalk(one);
		walk.MarkStart(walk.ParseCommit(one.Resolve("HEAD")));
		var list = new PlotCommitList<PlotLane>();
		list.Source(walk);
		list.FillTo(int.MaxValue);
		var lanes = Enumerable.Range(0, list.Size()).Select(i => list.Get(i)).Select(c => $"{c.ShortMessage} {c.Lane.Position} {c.ChildCount} {c.RefCount}");
		Assert.Equal(["Together 0 0 2", "Main 0 1 0", "Side 1 1 1", "First 0 2 0"], lanes);
	}

	[Fact]
	public void A_tool_of_the_user_gets_both_files()
	{
		Assert.SkipWhen(OperatingSystem.IsWindows(), "The command is one of a Unix shell.");
		MakeHistory();
		work.DoInstalled("one", "config", "diff.tool", "mine");
		work.DoInstalled("one", "config", "difftool.mine.cmd", "cat \"$LOCAL\" \"$REMOTE\"");
		using NGit.Repository one = Open("one");
		var tools = new DiffTools(one);
		Assert.Equal("mine", tools.GetDefaultToolName(false));
		var folder = new Sharpen.File(Path.Combine(work.Root, "one"));
		var result = tools.Compare(new FileElement("Main.txt", FileElement.Type.Local, folder), new FileElement("Side.txt", FileElement.Type.Remote, folder), tools.UserDefinedTools.Get("mine"), true);
		Assert.Equal(0, result.Rc);
		Assert.Equal("Main\nSide\n", System.Text.Encoding.UTF8.GetString(result.Stdout.ToByteArray()));
	}
}
