namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>What the views of an IDE ask for and do, in the forms that programs use.</summary>
public sealed class ViewTests : ComparingTests
{
	/// <summary>Commits with a merge, a renamed and a deleted file, a branch of a server, and changes of every kind.</summary>
	const string History = """
		real tag -a v1 -m One
		real tag light
		real checkout -qb topic
		real mv b.txt "moved there.txt"
		real commit -qm Moved
		real rm -q gone.txt
		real commit -qm Gone
		real checkout -q main
		write a.txt changed
		real commit -qam Changed
		real update-ref refs/remotes/origin/main HEAD~1
		real config remote.origin.url https://example.com/r.git
		real config remote.origin.fetch +refs/heads/*:refs/remotes/origin/*
		real config branch.main.remote origin
		real config branch.main.merge refs/heads/main
		""" + "\n";
	const string Changes = """
		write a.txt staged
		real mv gone.txt renamed.txt
		real add .
		write a.txt more
		write folder/new.txt new
		write [x].txt x
		""" + "\n";
	const string Conflict = """
		real checkout -qb topic
		write a.txt theirs
		real rm -q gone.txt
		real commit -qam Theirs
		real checkout -q main
		write a.txt ours
		write gone.txt changed
		real commit -qam Ours
		""" + "\n";

	[Theory]
	[InlineData("status --porcelain=v2 --branch -z --untracked-files=all\nstatus --porcelain=v2 --branch")]
	[InlineData("status -sb\nstatus --short --branch\nstatus --porcelain -b\nstatus -b\nreal branch -f topic main~1\nreal branch -u topic\nstatus -sb\nreal branch -D topic\nstatus -sb\nreal checkout -q --detach\nstatus -sb")]
	[InlineData("real checkout -q --orphan fresh\nstatus -sb")]
	[InlineData("real update-ref refs/remotes/origin/main topic\nstatus -sb")] // Both have commits of their own.
	[InlineData("for-each-ref \"--format=%(refname)%00%(objectname)%00%(*objectname)%00%(objecttype)%00%(HEAD)%00%(upstream)%00%(upstream:track)%00%(symref)%00%(contents)\" refs/heads refs/remotes refs/tags")]
	[InlineData("for-each-ref\nfor-each-ref --points-at=v1 --format=%(refname:short)\nfor-each-ref --merged topic --format=%(refname:lstrip=2) refs/tags\nfor-each-ref \"--format=%(upstream:short) %(upstream:track,nobracket)\"")]
	[InlineData("log -z --date-order -n 10 --format=%H%x00%P%x00%an%x00%ae%x00%s --stdin -- < main\\ntopic\\n")]
	[InlineData("log -n 1 --format=%B HEAD --\nlog -n 1 \"--format=%h %s\" topic --\nlog --format=%s topic --\nlog --format=%T main..topic")]
	[InlineData("diff-tree -r -M --no-commit-id -z --raw --numstat --root v1 --\ndiff-tree -r -M --raw --numstat v1 topic --\ndiff-tree -r -p -M topic~1 topic")]
	[InlineData("diff -p --unified=1000 --src-prefix=a/ --dst-prefix=b/ -M --cached\ndiff --no-ext-diff --no-textconv -- a.txt\ndiff --no-index -- a.txt renamed.txt")]
	[InlineData("cat-file \"--batch-check=%(objectname) %(objecttype)\" < v1\\nmain\\nnothing\\n\ncat-file blob main:a.txt")]
	[InlineData("rev-parse --verify --quiet HEAD\nrev-parse --verify --quiet nothing\nrev-parse --abbrev-ref=strict main\nrev-parse --show-prefix")]
	[InlineData("ls-files --unmerged -z\nconfig -z --get-regexp ^branch.main")]
	public void TellsWhatAViewShows(string commands) => Compare(History + Changes + commands);

	[Theory]
	[InlineData("--literal-pathspecs add -A --pathspec-from-file=- --pathspec-file-nul < [x].txt\\0a.txt\\0")]
	[InlineData("--literal-pathspecs reset --quiet --pathspec-from-file=- --pathspec-file-nul < a.txt\\0renamed.txt\\0gone.txt\\0")]
	[InlineData("--literal-pathspecs checkout --pathspec-from-file=- --pathspec-file-nul < a.txt\\0\n--literal-pathspecs clean --force --quiet -- [x].txt folder/new.txt")]
	[InlineData("clean -n\nclean\nclean -f\nclean -f -d -q\nadd --pathspec-from-file=- < a.txt\\n\nadd --pathspec-from-file=- < nothing\\n")]
	[InlineData("commit --quiet -F - < From input\\n\\nwith more\\n\ncommit --quiet --amend -F - < Again\\n\ntag -a -F - v2 HEAD < Two\\nlines\\n")]
	[InlineData("apply --cached - < diff --git a/a.txt b/a.txt\\n--- a/a.txt\\n+++ b/a.txt\\n@@ -1 +1,2 @@\\n staged\\n+and more\\n")]
	[InlineData("apply < --- a/a.txt\\n+++ b/a.txt\\n@@ -1 +1 @@\\n-more\\n+less\\n\\ No newline at end of file\\n--- /dev/null\\n+++ b/sub/a new.txt\\n@@ -0,0 +1 @@\\n+new\\n")]
	[InlineData("apply --check < --- a/a.txt\\n+++ b/a.txt\\n@@ -1 +1 @@\\n-more\\n+less\\n\napply < --- a/folder/new.txt\\n+++ /dev/null\\n@@ -1 +0,0 @@\\n-new\\n")]
	public void ChangesWhatAViewChooses(string commands) => Compare(Changes + commands);

	[Theory]
	[InlineData("merge --no-edit topic\nls-files --unmerged -z\nstatus --porcelain=v2 -z\nmerge --abort")]
	[InlineData("write b.txt mine\nmerge topic\nmerge --abort")] // The change that was there stays.
	[InlineData("merge topic\n--literal-pathspecs checkout --ours --pathspec-from-file=- --pathspec-file-nul < a.txt\\0\nadd a.txt\nrm --quiet --force gone.txt\ncommit --quiet -m Solved")]
	[InlineData("merge topic\ncheckout --quiet --theirs a.txt\ncheckout --quiet --theirs gone.txt\nreset --quiet --mixed HEAD --")]
	[InlineData("cherry-pick topic\nls-files --unmerged -z\nrev-parse --verify --quiet CHERRY_PICK_HEAD\n--literal-pathspecs checkout --theirs --pathspec-from-file=- --pathspec-file-nul < a.txt\\0\nadd a.txt gone.txt\nstatus --porcelain=v2 --branch -z\ncherry-pick --continue")]
	[InlineData("rebase topic\nrev-parse --verify --quiet REBASE_HEAD\nfor-each-ref --points-at=REBASE_HEAD --format=%(refname:short)\nadd a.txt gone.txt\nstatus --porcelain=v2 -z\nrebase --continue")]
	[InlineData("checkout --quiet --detach topic --\nrebase --autostash main\nrebase --abort\nstatus -sb")]
	public void SolvesConflicts(string commands) => Compare(Conflict + commands);

	[Theory]
	[InlineData("merge --no-edit --no-ff topic")]
	[InlineData("merge --squash topic\ncommit --no-edit --quiet")]
	[InlineData("branch --no-track other topic\nbranch -m other third\nbranch -D third\ncheckout --quiet --detach topic --")]
	public void MergesAndBranches(string commands) => Compare(History + commands);

	/// <summary>A patch can come from anywhere.</summary>
	[Theory]
	[InlineData("../outside.txt", "invalid path")]
	[InlineData(".git/config", "invalid path")]
	[InlineData("link/file.txt", "beyond a symbolic link")]
	public void AppliesNoPatchOutsideOfTheFolder(string path, string message)
	{
		if (OperatingSystem.IsWindows() && path.StartsWith("link"))
			return; // Making a link needs a right there.
		if (path.StartsWith("link"))
			Directory.CreateSymbolicLink(Path.Combine(workspace.Root, "own/link"), workspace.Create("elsewhere"));
		var (code, text) = workspace.Run("own", ["apply"], input: $"--- /dev/null\n+++ b/{path}\n@@ -0,0 +1 @@\n+x\n");
		Assert.NotEqual(0, code);
		Assert.Contains(message, text);
		Assert.False(File.Exists(Path.Combine(workspace.Root, "outside.txt")));
		Assert.Empty(Directory.Exists(Path.Combine(workspace.Root, "elsewhere")) ? Directory.GetFiles(Path.Combine(workspace.Root, "elsewhere")) : []);
	}

	[Theory]
	[InlineData("am x.patch")]
	[InlineData("bisect start")]
	public void SaysWhatItDoesNotHave(string command)
	{
		var (code, text) = workspace.Run("own", command.Split(' '));
		Assert.Equal(1, code);
		Assert.Equal($"error: the built-in git cannot do this: it has no {command.Split(' ')[0]}.\n", text);
	}

	/// <summary>A command that fails while a pack is open leaves nothing behind for the next one.</summary>
	[Fact]
	public void ReadsPacksAfterErrors()
	{
		workspace.DoInstalled("own", "gc", "-q");
		for (int i = 0; i < 50; i++) {
			Assert.Equal(128, workspace.Run("own", ["show", "HEAD:nothing"]).Code);
			Assert.Equal("b\n", workspace.Do("own", "show", "HEAD:b.txt"));
		}
	}
}
