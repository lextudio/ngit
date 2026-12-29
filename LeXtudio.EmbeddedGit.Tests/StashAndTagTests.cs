namespace LeXtudio.EmbeddedGit.Tests;

public sealed class StashAndTagTests : ComparingTests
{
	/// <summary>Changes of every kind.</summary>
	void Change()
	{
		workspace.Write("own/a.txt", "one\n2\nthree\n");
		workspace.Write("own/b.txt", "staged\n");
		workspace.Write("own/added.txt", "added\n");
		workspace.DoInstalled("own", "add", "b.txt", "added.txt");
		workspace.Write("own/b.txt", "staged\nand more\n");
		workspace.Write("own/folder/unknown.txt", "unknown\n");
		workspace.Write("own/ignored.log", "ignored\n");
		File.Delete(Path.Combine(workspace.Root, "own/gone.txt"));
	}

	[Theory]
	[InlineData("stash\nstash list\nstash show\nstash show -p\nstash show --name-status 0\nstash pop")]
	[InlineData("stash push -m \"My work\"\nstash apply\nreset -q --hard\nstash apply --index stash@{0}\nreset -q --hard\nstash drop\nstash drop")]
	[InlineData("stash push -u -m All\nstash show -u\nstash show --include-untracked --name-only\nstash pop --index")]
	[InlineData("stash -a\nstash show -u\nstash pop -q")]
	[InlineData("stash push --keep-index\nstash list")]
	[InlineData("stash -q\nwrite a.txt again\nstash\nstash list\nstash drop 1\nstash list\nstash drop stash@{1}\nstash pop stash@{0}")]
	[InlineData("stash\nwrite a.txt again\nstash -m Second\nstash pop stash@{1}\nstash drop 5\nstash show x\nstash clear\nstash list\nstash pop\nstash show")]
	public void PutsChangesAsideAndTakesThemBack(string commands)
	{
		Change();
		Compare(commands);
	}

	[Theory]
	[InlineData("stash\nstash list\nstash show\nstash pop\nstash clear\nstash pop stash@{0}")]
	// A conflict in the file, and one with a change that is not committed: the entry stays.
	[InlineData("write a.txt mine\nstash\nwrite a.txt theirs\ncommit -qam Theirs\nstash pop\nstash list")]
	[InlineData("write a.txt mine\nstash\nwrite a.txt theirs\nstash pop\nstash apply")]
	[InlineData("write new.txt mine\nstash -u\nwrite new.txt theirs\nstash pop")]
	public void KeepsAnEntryThatCannotBeTakenBack(string commands) => Compare(commands);

	[Theory]
	[InlineData("tag\ntag v1\ntag v1\ntag v1.1 HEAD\ntag -a v2 -m Two\ntag -am \"Three\" v3 v1\ntag -m One -m Two v4\ntag\ntag -l v1*\ntag --list v1* v2 v1\ntag -l none")]
	[InlineData("tag -a v1 -m \"# no comment\"\ntag -f v1\ntag -f v1\ntag -d v1 none\ntag -d v1\ntag bad..name\ntag v2 nothing")]
	[InlineData("tag -a v1 -m One\nshow v1\ntag group/v1\ntag -l gr*\nlog --oneline v1")]
	public void MakesAndDeletesTags(string commands) => Compare(commands);

	[Fact]
	public void SaysWhatItCannotDo()
	{
		workspace.Write("own/a.txt", "changed\n");
		Assert.Contains("not those of single paths", workspace.Run("own", ["stash", "push", "a.txt"]).Text);
		Assert.Contains("not those of single paths", workspace.Run("own", ["stash", "--", "a.txt"]).Text);
		Assert.Contains("only push, list", workspace.Run("own", ["stash", "branch", "x"]).Text);
		Assert.Contains("cannot sign", workspace.Run("own", ["tag", "-s", "v1"]).Text);
		Assert.Contains("no editor", workspace.Run("own", ["tag", "-a", "v1"]).Text);
		Assert.Equal("changed\n", workspace.Read("own/a.txt"));
		workspace.Do("own", "stash");
		workspace.Write("own/b.txt", "staged\n");
		workspace.Do("own", "add", "b.txt");
		var (code, text) = workspace.Run("own", ["stash", "pop"]);
		Assert.Equal(1, code);
		Assert.Contains("there are staged changes", text);
		Assert.NotEqual("", workspace.Do("own", "stash", "list"));
	}

	[Fact]
	public void ExchangesTags()
	{
		workspace.Create("server");
		using var server = new Server(Path.Combine(workspace.Root, "server"));
		workspace.DoInstalled("server", "init", "-q", "--bare", "r.git");
		workspace.DoInstalled("own", "remote", "add", "origin", server.Address + "r.git");
		workspace.DoInstalled("own", "push", "-q", "-u", "origin", "main");
		workspace.Do("own", "tag", "light");
		workspace.Do("own", "tag", "-m", "Two", "v2");
		Assert.Contains(" * [new tag]         light -> light\n", workspace.Do("own", "push", "origin", "light"));
		Assert.Contains("Everything up-to-date", workspace.Do("own", "push", "origin", "refs/tags/light"));
		string text = workspace.Do("own", "push", "--tags");
		Assert.Contains("[new tag]         v2 -> v2", text);
		Assert.DoesNotContain("light", text);
		Assert.Equal("light\nv2\n", workspace.DoInstalled("server/r.git", "tag"));
		workspace.Do("", "clone", server.Address + "r.git", "other");
		Assert.Equal("light\nv2\n", workspace.DoInstalled("other", "tag"));

		// A tag does not move by itself, neither there nor here.
		workspace.Write("own/a.txt", "next\n");
		workspace.Do("own", "commit", "-qam", "Next");
		workspace.Do("own", "tag", "-f", "light");
		workspace.Do("own", "tag", "-f", "-m", "New", "v2");
		workspace.Do("own", "tag", "v3");
		(int code, text) = workspace.Run("own", ["push", "origin", "main", "--tags"]);
		Assert.Equal(1, code);
		Assert.Contains("main -> main", text);
		Assert.Contains(" ! [rejected]        light -> light (already exists)", text);
		Assert.Equal("light\nv2\nv3\n", workspace.DoInstalled("server/r.git", "tag"));
		Assert.Contains("(forced update)", workspace.Do("own", "push", "--force", "origin", "light"));
		Assert.Contains("(forced update)", workspace.Do("own", "push", "origin", "+v2"));
		string before = workspace.DoInstalled("other", "rev-parse", "light", "v2");
		Assert.Contains("[new tag]          v3 -> v3", workspace.Do("other", "fetch"));
		(code, text) = workspace.Run("other", ["fetch", "--tags"]);
		Assert.Equal(1, code);
		Assert.Contains("light -> light  (would clobber existing tag)", text);
		Assert.Contains("v2 -> v2  (would clobber existing tag)", text);
		Assert.Equal(before, workspace.DoInstalled("other", "rev-parse", "light", "v2"));
		workspace.Do("other", "fetch", "--tags", "--force");
		Assert.Equal(workspace.DoInstalled("own", "rev-parse", "light", "v2"), workspace.DoInstalled("other", "rev-parse", "light", "v2"));

		// One that no branch has comes only with --tags.
		workspace.DoInstalled("own", "checkout", "-q", "--detach");
		workspace.DoInstalled("own", "commit", "-q", "--allow-empty", "-m", "Alone");
		workspace.Do("own", "tag", "alone");
		workspace.Do("own", "push", "origin", "alone");
		workspace.Do("other", "fetch");
		Assert.DoesNotContain("alone", workspace.DoInstalled("other", "tag"));
		workspace.Do("other", "fetch", "--tags");
		Assert.Contains("alone", workspace.DoInstalled("other", "tag"));

		Assert.Contains("- [deleted]         light", workspace.Do("own", "push", "origin", "--delete", "light"));
		workspace.Do("own", "push", "origin", ":v3");
		Assert.Equal("alone\nv2\n", workspace.DoInstalled("server/r.git", "tag"));
		(code, text) = workspace.Run("own", ["push", "origin", ":none"]);
		Assert.Equal(1, code);
		Assert.Contains("unable to delete 'none': remote ref does not exist", text);
		workspace.DoInstalled("other", "fsck", "--strict");
	}
}
