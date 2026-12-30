using System.Text.RegularExpressions;

namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>The same commands with both kinds of git, each in a copy of the same repository.</summary>
public abstract class ComparingTests : IDisposable
{
	private protected readonly Workspace workspace = new();

	protected ComparingTests()
	{
		workspace.Create("own");
		workspace.DoInstalled("own", "init", "-q");
		workspace.Write("own/a.txt", "one\ntwo\nthree\n");
		workspace.Write("own/b.txt", "b\n");
		workspace.Write("own/gone.txt", "gone\n");
		workspace.Write("own/.gitignore", "*.log\n");
		workspace.DoInstalled("own", "add", ".");
		Assert.Equal(0, workspace.RunInstalled("own", ["commit", "-qm", "First"], date: Date).Code);
	}

	public void Dispose() => workspace.Dispose();

	static readonly string[] States = ["status --porcelain", "stash list", "tag -n9", "diff", "diff --cached", "for-each-ref --format=%(refname)", "log --all --topo-order --format=%s%n%b"];

	/// <summary>More that has to be the same after each command, as arguments of the installed git.</summary>
	private protected virtual string[] MoreStates => [];

	/// <summary>
	/// Runs the commands, one per line, and compares what they say and leave behind. "write file text" changes a file, "real ..." prepares both
	/// with the installed git, and what follows " &lt; " is the input, with \n and \0.
	/// </summary>
	protected void Compare(string commands)
	{
		foreach (string file in Directory.EnumerateFiles(Path.Combine(workspace.Root, "own"), "*", SearchOption.AllDirectories)) {
			string copy = file.Replace(Path.Combine(workspace.Root, "own"), Path.Combine(workspace.Root, "real"));
			Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
			File.Copy(file, copy);
		}
		workspace.DoInstalled("real", "update-index", "-q", "--refresh", "--really-refresh");
		foreach (string line in commands.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) {
			string[] parts = line.Split(" < ", 2);
			string command = parts[0];
			string? input = parts.Length > 1 ? parts[1].Replace("\\n", "\n").Replace("\\0", "\0") : null;
			string[] arguments = [.. Regex.Matches(command, "\"([^\"]*)\"|\\S+").Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Value)];
			if (arguments[0] == "write") {
				workspace.Write("own/" + arguments[1], (arguments[2] == "" ? "" : arguments[2].Replace("\\n", "\n") + "\n"));
				workspace.Write("real/" + arguments[1], (arguments[2] == "" ? "" : arguments[2].Replace("\\n", "\n") + "\n"));
				continue;
			}
			if (arguments[0] == "real") {
				Assert.Equal(workspace.RunInstalled("real", arguments[1..], date: Date).Code, workspace.RunInstalled("own", arguments[1..], date: Date).Code);
				continue;
			}
			var expected = workspace.RunInstalled("real", arguments, input);
			var result = workspace.Run("own", arguments, input: input);
			// A stash that fails gives 1 or 128, depending on the version of git.
			bool isStash = arguments[0] == "stash";
			string expectedCode = isStash && expected.Code != 0 ? "failed" : expected.Code.ToString(), code = isStash && result.Code != 0 ? "failed" : result.Code.ToString();
			Same($"{command}: {expectedCode}\n{Clean(expected.Text)}", $"{command}: {code}\n{Clean(result.Text)}");
			foreach (string state in States.Concat(MoreStates))
				Same($"{command}, {state}\n{Clean(workspace.DoInstalled("real", state.Split(' ')))}", $"{command}, {state}\n{Clean(workspace.DoInstalled("own", state.Split(' ')))}");
		}
		workspace.DoInstalled("own", "fsck", "--strict");
	}

	/// <summary>With both texts whole if they differ.</summary>
	static void Same(string expected, string actual) => Assert.True(expected == actual, $"The installed git:\n{expected}\nThis one:\n{actual}");

	const string Date = "2020-01-02T03:04:05Z"; // The same for all, as the order can depend on it.

	/// <summary>The commits of the two have different times. The real one also says which files it merges, and names renamed ones. NGit makes no entry in the log of a reference that
	/// stays where it is.</summary>
	static string Clean(string text) => Regex.Replace(Regex.Replace(text, @"\b[0-9a-f]{7,40}\b", "#"), @"Auto-merging .*\n|Already up to date.\n| rename .*%\)\n|Date: .*|(?<=\n|^)reset: moving to .*\n", "").Replace('\0', '|');
}
