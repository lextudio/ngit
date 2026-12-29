namespace LeXtudio.EmbeddedGit.Tests;

public sealed class LocalTests : IDisposable
{
	readonly Workspace workspace = new();

	public void Dispose() => workspace.Dispose();

	/// <summary>A repository with two commits, made by this git, and changes of every kind.</summary>
	void Prepare()
	{
		workspace.Create("work");
		workspace.Do("work", "init", "-q");
		workspace.Write("work/a.txt", "one\ntwo\nthree\n");
		workspace.Write("work/folder/b.txt", "b\n");
		workspace.Write("work/gone.txt", "gone\n");
		workspace.Do("work", "add", ".");
		workspace.Do("work", "commit", "-q", "-m", "First");
		workspace.Write("work/a.txt", "one\n2\nthree\n");
		workspace.Do("work", "commit", "-qam", "Second: 你好");
		workspace.Write("work/a.txt", "one\n2\nthree\nfour\n");
		workspace.Write("work/staged file.txt", "new\n");
		workspace.Do("work", "add", "staged file.txt");
		workspace.Write("work/folder/new.txt", "new\n");
		File.Delete(Path.Combine(workspace.Root, "work/gone.txt"));
	}

	[Theory]
	[InlineData("work", "status")]
	[InlineData("work", "status --porcelain=v1 --untracked-files=all --ignored=no")]
	[InlineData("work/folder", "status -s")]
	[InlineData("work", "diff")]
	[InlineData("work", "diff --staged")]
	[InlineData("work", "diff --stat HEAD~1 HEAD")]
	[InlineData("work/folder", "diff -- ../a.txt")]
	[InlineData("work", "log")]
	[InlineData("work", "log --oneline -n1")]
	[InlineData("work", "log --stat -- a.txt")]
	[InlineData("work", "show HEAD")]
	[InlineData("work", "show HEAD~1:folder/b.txt")]
	[InlineData("work", "ls-files")]
	[InlineData("work/folder", "ls-tree HEAD b.txt")]
	[InlineData("work", "rev-parse HEAD")]
	[InlineData("work", "branch")]
	[InlineData("work", "log nothing")]
	public void AnswersLikeTheInstalledOne(string folder, string command)
	{
		Prepare();
		string[] arguments = command.Split(' ');
		var (code, text) = workspace.RunInstalled(folder, arguments);
		var (ownCode, ownText) = workspace.Run(folder, arguments);
		if (command == "log nothing") { // It adds a hint.
			Assert.Equal(code, ownCode);
			Assert.StartsWith(ownText.TrimEnd(), text);
			return;
		}
		Assert.Equal(text, ownText);
		Assert.Equal(code, ownCode);
	}

	[Fact]
	public void MakesRepositoriesThatAreInOrder()
	{
		Prepare();
		workspace.Do("work", "switch", "-c", "topic");
		workspace.Do("work", "add", "-A");
		workspace.Do("work", "commit", "-m", "Everything");
		workspace.Do("work", "switch", "main");
		Assert.False(File.Exists(Path.Combine(workspace.Root, "work/folder/new.txt")));
		workspace.Write("work/other.txt", "other\n");
		workspace.Do("work", "add", "other.txt");
		workspace.Do("work", "commit", "-m", "Other");
		workspace.Do("work", "merge", "topic");
		Assert.Equal("", workspace.DoInstalled("work", "status", "--porcelain"));
		workspace.DoInstalled("work", "fsck", "--strict");
		Assert.Equal("5", workspace.DoInstalled("work", "rev-list", "--count", "HEAD").Trim());
	}

	[Fact]
	public void KeepsBothSidesOfAConflict()
	{
		Prepare();
		workspace.Do("work", "reset", "--hard");
		workspace.Do("work", "switch", "-c", "topic");
		workspace.Write("work/a.txt", "theirs\n");
		workspace.Do("work", "commit", "-am", "Theirs");
		workspace.Do("work", "switch", "main");
		workspace.Write("work/a.txt", "ours\n");
		workspace.Do("work", "commit", "-am", "Ours");
		var (code, text) = workspace.Run("work", ["merge", "topic"]);
		Assert.Equal(1, code);
		Assert.Contains("CONFLICT (content): Merge conflict in a.txt", text);
		Assert.Equal("<<<<<<< HEAD\nours\n=======\ntheirs\n>>>>>>> topic\n", workspace.Read("work/a.txt"));
		workspace.Write("work/a.txt", "both\n");
		workspace.Do("work", "commit", "-aqm", "Both");
		workspace.DoInstalled("work", "fsck", "--strict");
	}

	[Fact]
	public void RunsAgainAfterErrors()
	{
		Prepare();
		Assert.Equal(128, workspace.Run("", ["status"]).Code);
		Assert.Equal(1, workspace.Run("work", ["no-such-command"]).Code);
		Assert.Equal(128, workspace.Run("work", ["show", "nothing"]).Code);
		Assert.Contains("Second", workspace.Do("work", "log", "--oneline"));
	}

	/// <summary>An IDE asks after every change, for days.</summary>
	[Fact]
	public void DoesNotGrow()
	{
		Prepare();
		long before = 0;
		for (int i = 0; i < 1500; i++) {
			if (i == 300)
				before = Memory();
			workspace.Do("work", "status", "--porcelain");
			workspace.Do("work", "blame", "--porcelain", "--", "folder/b.txt");
			workspace.Do("work", "log", "-n1");
			workspace.Run("work", ["show", "nothing"]);
		}
		Assert.InRange(Memory() - before, long.MinValue, 2 << 20);

		// What is still in use. The memory of the process also has what the collector keeps for later.
		static long Memory() => GC.GetTotalMemory(forceFullCollection: true);
	}
}
