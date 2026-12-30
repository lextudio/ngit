namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>cherry-pick, revert and rebase.</summary>
public sealed class ReplayTests : ComparingTests
{
	/// <summary>On "topic" a new file, a change that does not fit with that of "main", and another new file.</summary>
	const string History = """
		real checkout -qb topic
		write t1.txt 1
		real add .
		real commit -qm T1
		write a.txt theirs
		real commit -qam T2
		write t3.txt 3
		real add .
		real commit -qm T3
		real checkout -q main
		write a.txt ours
		real commit -qam Main
		real tag main0
		""" + "\n";

	private protected override string[] MoreStates => ["reflog --format=%gs", "ls-files -s"];

	void CompareAll(string commands) => Compare(History + commands);

	[Theory]
	[InlineData("cherry-pick topic~2\ncherry-pick topic\nstatus")]
	[InlineData("cherry-pick topic~1\nstatus\ncherry-pick --continue\ncommit -m x\nwrite a.txt both\nadd a.txt\nstatus\ncherry-pick --continue\nstatus")]
	[InlineData("cherry-pick topic~1\nwrite a.txt both\ncommit -qam Mine\nstatus\nlog -n 1 --format=%an%s%b")]
	[InlineData("cherry-pick topic~1\nwrite b.txt changed\ncherry-pick --skip\nstatus\ncherry-pick --skip\ncherry-pick --abort\ncherry-pick --continue\ncherry-pick --quit")]
	[InlineData("cherry-pick topic~1\nwrite b.txt changed\ncherry-pick --abort\nstatus -s\ncherry-pick topic~1\ncherry-pick topic\nmerge topic\ncommit --amend -m x\nreset --hard\nstatus")]
	[InlineData("cherry-pick topic~2\ncherry-pick topic~2\nstatus\ncommit --allow-empty --no-edit\ncherry-pick topic~2\ncherry-pick --skip\ncherry-pick topic~2\ncherry-pick --abort")]
	[InlineData("cherry-pick -x topic~2\ncherry-pick -x HEAD\ncherry-pick -x topic\nshow\ncherry-pick -x --continue\ncherry-pick nothing\ncherry-pick HEAD..HEAD")]
	[InlineData("cherry-pick --no-commit topic~2 topic\nstatus\ncherry-pick topic\ncherry-pick -n topic~1\nstatus\nwrite a.txt both\nadd .\ncommit -m Both")]
	[InlineData("write a.txt dirty\ncherry-pick topic~1\ncherry-pick -n topic~1\ncherry-pick topic\nadd a.txt\ncherry-pick topic\nstatus -s")]
	[InlineData("write t1.txt untracked\ncherry-pick topic~2")]
	public void PicksOneCommit(string commands) => CompareAll(commands);

	[Theory]
	[InlineData("cherry-pick topic~3..topic\nstatus\ncherry-pick topic\ncherry-pick topic topic\nwrite a.txt both\nadd .\ncherry-pick --continue\nstatus")]
	[InlineData("cherry-pick main..topic\ncherry-pick --skip\nlog --oneline -n 3")]
	[InlineData("cherry-pick topic topic~1\ncherry-pick --abort\nstatus\ncherry-pick topic~1 topic~2\nwrite a.txt both\ncommit -qam Mine\nstatus\ncherry-pick --skip\ncherry-pick --continue\nstatus")]
	[InlineData("cherry-pick topic~1 topic~2\nwrite a.txt both\ncommit -qam Mine\ncherry-pick --abort\nstatus\ncherry-pick topic topic~1\ncherry-pick --quit\nstatus\nreset --hard")]
	[InlineData("cherry-pick -x ^main topic\nwrite a.txt both\nadd .\nreal cherry-pick --continue")] // The other one goes on.
	[InlineData("real cherry-pick -x main..topic~1\nwrite a.txt both\nadd .\ncherry-pick --continue")]
	[InlineData("write a.txt dirty\ncherry-pick topic~2 topic~1\nstatus")]
	public void PicksSeveralCommits(string commands) => CompareAll(commands.Replace("real cherry-pick -x main..topic~1", "real cherry-pick -x main..topic~2\ncherry-pick topic~1"));

	[Theory]
	[InlineData("revert --no-edit HEAD\nrevert --no-edit HEAD\nrevert --no-edit HEAD\nlog\nstatus")]
	[InlineData("revert --no-edit topic~1\nstatus\nrevert --continue\nwrite a.txt both\nadd a.txt\nstatus\nrevert --continue\nstatus")]
	[InlineData("revert --no-edit topic~1\nrevert --skip\nrevert --no-edit topic~1\nrevert --abort\nrevert --abort\nrevert --skip\nrevert --no-edit topic\nstatus")]
	[InlineData("revert --no-edit HEAD~1..HEAD\nrevert -n HEAD\nstatus\ncommit -m Again\nrevert --no-edit topic~2..topic\nstatus\nrevert --abort")]
	[InlineData("real branch early topic~2\ncherry-pick topic\nmerge early\ncherry-pick HEAD\nrevert --no-edit HEAD\nrevert --no-edit -m 1 HEAD\nrevert --no-edit -m 3 HEAD~1\nrevert -m 0 HEAD\ncherry-pick -m 1 HEAD~1\nlog")]
	public void TakesCommitsBack(string commands) => CompareAll(commands);

	[Theory]
	[InlineData("rebase topic~2\nstatus\nrebase topic\nstatus\nstatus -sb\nbranch\nstatus --porcelain=v2 --branch\nrebase topic\nrebase --continue\nwrite a.txt both\nadd a.txt\nstatus\nrebase --continue\nstatus\nrebase topic")]
	[InlineData("checkout -q topic\nrebase main\nstatus\nrebase --skip\nlog\nstatus")]
	[InlineData("checkout -q topic\nrebase main\nwrite b.txt changed\nrebase --continue\nwrite a.txt both\nadd a.txt\nrebase --continue\nrebase --abort\nstatus\nrebase --abort\nrebase --continue\nrebase --skip")]
	[InlineData("checkout -q topic\nrebase main\nwrite a.txt both\nadd a.txt\ncommit -qm Mine\nstatus\nrebase --continue\nstatus")]
	[InlineData("checkout -q topic\nrebase main\ncheckout --ours a.txt\nadd a.txt\nstatus\nrebase --continue\nlog --format=%s")]
	[InlineData("checkout -q --detach topic\nrebase main\nstatus\nrebase --abort\nrebase main\nwrite a.txt both\nadd .\nrebase --continue\nstatus -s")]
	[InlineData("rebase --onto main topic~1 topic\nbranch\nrebase main\nrebase topic main\nrebase nothing\nrebase --onto nothing main\nrebase main nothing")]
	[InlineData("rebase\nswitch topic\nrebase topic~1\nrebase topic~2 main\nrebase --quit\nstatus -s")]
	[InlineData("write b.txt dirty\nrebase topic~2\nadd b.txt\nrebase topic~2\nwrite b.txt more\nrebase topic~2\nrebase --autostash topic~2\nstatus -s\nstash list")]
	[InlineData("write b.txt dirty\nrebase --autostash topic\nrebase --abort\nstatus -s\nrebase --autostash topic\nwrite a.txt both\nadd a.txt\nrebase --continue\nstatus -s")]
	[InlineData("checkout -q topic\nwrite a.txt dirty\nrebase --autostash main~1\nrebase --autostash --onto main topic~1\nstatus -s\nstash list")]
	[InlineData("write t1.txt untracked\nrebase topic~2\nstatus -s")]
	[InlineData("checkout -q topic\nreal rebase main\nwrite a.txt both\nadd a.txt\nrebase --continue")]
	[InlineData("checkout -q topic\nrebase main\nwrite a.txt both\nadd a.txt\nreal rebase --continue")]
	// Commits that are there already, or become empty, or were empty.
	[InlineData("cherry-pick topic~2\ncommit --allow-empty -qm Empty\nrebase topic~2\nlog --format=%s\ncherry-pick topic\nrebase topic~2")]
	[InlineData("checkout -q -b other topic~2\nwrite t3.txt 3\nadd .\nwrite t4.txt 4\nadd .\ncommit -qm \"Three and four\"\nrebase topic\nlog --stat")]
	[InlineData("checkout -q -b other topic~2\nwrite t3.txt 3\nadd .\ncommit -qm Same\nwrite a.txt theirs\ncommit -qam \"Same too\"\nrebase topic\nlog --format=%s")]
	// A merge goes away.
	[InlineData("checkout -q topic~2\nswitch -c other\nwrite o.txt o\nadd .\ncommit -qm Other\nmerge -q --no-edit topic\nrebase main~1\nlog --format=%s\nrebase topic~1\nlog --format=%s")]
	public void MakesCommitsAgainOnAnotherBase(string commands) => CompareAll(commands);

	[Theory]
	[InlineData("write \"new name.txt\" new\nreal add .\nreal commit -qm Next\nreal checkout -q topic\nreal mv a.txt moved.txt\nreal rm -q b.txt\nreal commit -qam Moved\nrebase main\nstatus\nls-files --unmerged -z\nrebase --abort")]
	[InlineData("real rm -q a.txt\nreal commit -qm Gone\ncherry-pick topic~1\nstatus\nls-files --unmerged\nadd a.txt\ncherry-pick --continue")]
	[InlineData("write t1.txt mine\nreal add .\nreal commit -qm Mine\ncherry-pick topic~2\nstatus\nrm --cached -q t1.txt\nstatus")]
	public void TellsOfOtherConflicts(string commands) => CompareAll(commands);

	[Fact]
	public void KeepsTheAuthor()
	{
		workspace.DoInstalled("own", "checkout", "-qb", "topic");
		foreach (string name in (string[])["O'Neil", "Zoë"]) {
			workspace.Write("own/a.txt", name + "\n");
			workspace.DoInstalled("own", "commit", "-qam", name, $"--author={name} <n@example.com>", "--date=2001-02-03T04:05:06+0700");
		}
		workspace.DoInstalled("own", "checkout", "-q", "main");
		workspace.Write("own/a.txt", "other\n");
		workspace.DoInstalled("own", "commit", "-qam", "Other");
		Assert.Equal(1, workspace.Run("own", ["cherry-pick", "topic~1"]).Code);
		workspace.Write("own/a.txt", "both\n");
		workspace.Do("own", "add", "a.txt");
		Assert.Contains(" Author: O'Neil <n@example.com>\n", workspace.Do("own", "cherry-pick", "--continue"));
		Assert.Equal("O'Neil 2001-02-03T04:05:06+07:00 Ada\n", workspace.DoInstalled("own", "log", "-1", "--format=%an %aI %cn"));
		workspace.DoInstalled("own", "checkout", "-q", "topic");
		Assert.Equal(1, workspace.Run("own", ["rebase", "main"]).Code);
		Assert.Contains("GIT_AUTHOR_NAME='O'\\''Neil'\n", workspace.Read("own/.git/rebase-merge/author-script"));
		Assert.Equal(1, workspace.Run("own", ["rebase", "--skip"]).Code);
		workspace.Write("own/a.txt", "all\n");
		workspace.Do("own", "add", "a.txt");
		workspace.Do("own", "rebase", "--continue");
		Assert.Equal("Zoë 2001-02-03T04:05:06+07:00 Ada\n", workspace.DoInstalled("own", "log", "-1", "--format=%an %aI %cn"));
	}
}
