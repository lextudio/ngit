using System.Text.RegularExpressions;

namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>What ios/diff does with many made texts, beside the installed git.</summary>
public sealed class TextTests : IDisposable
{
	const int Count = 150;

	readonly Workspace workspace = new();
	readonly Random random = new(20); // Always the same texts.

	public void Dispose() => workspace.Dispose();

	/// <summary>Lines of which many are there more than once, as in a program.</summary>
	List<string> MakeText() => [.. Enumerable.Range(0, random.Next(60)).Select(i => random.Next(3) switch { 0 => "", 1 => "\t}", _ => $"\tcall({random.Next(40)});" })];

	List<string> Change(List<string> text)
	{
		List<string> changed = [.. text];
		for (int i = random.Next(1, 5); i > 0; i--) {
			int start = random.Next(changed.Count + 1);
			changed.RemoveRange(start, Math.Min(random.Next(4), changed.Count - start));
			changed.InsertRange(start, Enumerable.Range(0, random.Next(4)).Select(_ => random.Next(4) == 0 ? "\t}" : $"\tcall({random.Next(80)});"));
		}
		return changed;
	}

	string Join(List<string> text)
	{
		string end = random.Next(4) == 0 ? "\r\n" : "\n";
		string joined = string.Concat(text.Select(line => line + end));
		return text.Count > 0 && random.Next(8) == 0 ? joined[..^end.Length] : joined;
	}

	static string Name(int i) => $"{i:000}.txt";

	void Commit(string message, IReadOnlyList<string> texts)
	{
		for (int i = 0; i < texts.Count; i++)
			workspace.Write("work/" + Name(i), texts[i]);
		workspace.DoInstalled("work", "add", ".");
		workspace.DoInstalled("work", "commit", "-qm", message);
	}

	void Create()
	{
		workspace.Create("work");
		workspace.DoInstalled("work", "init", "-q");
	}

	[Fact]
	public void MakesPatchesThatTheInstalledOneTakes()
	{
		List<string>[] before = [.. Enumerable.Range(0, Count).Select(_ => MakeText())];
		string[] after = [.. before.Select(text => Join(Change(text)))];
		Create();
		Commit("Before", [.. before.Select(Join)]);
		Commit("After", after);
		string patch = workspace.Do("work", "diff", "HEAD~1", "HEAD"), expected = workspace.DoInstalled("work", "diff", "HEAD~1", "HEAD");

		workspace.DoInstalled("work", "reset", "-q", "--hard", "HEAD~1");
		var (code, text) = workspace.RunInstalled("work", ["apply", "-"], patch);
		Assert.True(code == 0, text);
		for (int i = 0; i < Count; i++)
			Assert.Equal(after[i], workspace.Read("work/" + Name(i)));

		// Where there are several ways to say it, the two need not agree always.
		HashSet<string> own = [.. patch.Split("diff --git ")];
		string[] others = expected.Split("diff --git ");
		Assert.InRange(others.Count(own.Contains), others.Length * 9 / 10, others.Length);
	}

	/// <summary>Blame uses the same comparison in another way. That it agrees shows that it counts right.</summary>
	[Fact]
	public void FindsWhoWroteALineLikeTheInstalledOne()
	{
		const int count = 40;
		List<string>[] before = [.. Enumerable.Range(0, count).Select(_ => MakeText())];
		Create();
		Commit("Before", [.. before.Select(Join)]);
		Commit("After", [.. before.Select(text => Join(Change(text)))]);
		int same = Enumerable.Range(0, count).Count(i => Find(workspace.DoInstalled("work", "blame", "--porcelain", "--", Name(i))) == Find(workspace.Do("work", "blame", "--porcelain", "--", Name(i))));
		Assert.InRange(same, count * 9 / 10, count);

		static string Find(string text) => string.Join('\n', Regex.Matches(text, @"^[0-9a-f]{40} \d+ \d+", RegexOptions.Multiline));
	}

	[Fact]
	public void MergesLikeTheInstalledOne()
	{
		var texts = Enumerable.Range(0, Count).Select(_ => {
			List<string> text = MakeText();
			return (Base: Join(text), Ours: Join(Change(text)), Theirs: Join(Change(text)));
		}).ToArray();
		Create();
		Commit("Base", [.. texts.Select(text => text.Base)]);
		workspace.DoInstalled("work", "switch", "-qc", "topic");
		Commit("Theirs", [.. texts.Select(text => text.Theirs)]);
		workspace.DoInstalled("work", "switch", "-q", "main");
		Commit("Ours", [.. texts.Select(text => text.Ours)]);
		Assert.Equal(1, workspace.Run("work", ["merge", "topic"]).Code);

		int clean = 0, same = 0;
		for (int i = 0; i < Count; i++) {
			workspace.Write("base", texts[i].Base);
			workspace.Write("ours", texts[i].Ours);
			workspace.Write("theirs", texts[i].Theirs);
			var (conflicts, expected) = workspace.RunInstalled("", ["merge-file", "-p", "-q", "-L", "HEAD", "-L", "base", "-L", "topic", "ours", "base", "theirs"]);
			string text = workspace.Read("work/" + Name(i));
			Assert.True(conflicts == 0 != text.Contains("<<<<<<< HEAD"), $"{Name(i)}: {conflicts}\n{expected}\n--- own\n{text}");
			if (conflicts == 0) {
				Assert.Equal(expected, text);
				clean++;
			}
			if (text == expected)
				same++;
		}
		Assert.InRange(clean, 20, Count - 20); // The texts are a test for both.
		Assert.InRange(same, Count * 9 / 10, Count);
	}

	[Theory]
	[InlineData("merge")]
	[InlineData("diff3")]
	[InlineData("zdiff3")]
	public void ShowsConflictsInEveryStyle(string style)
	{
		(string Base, string Ours, string Theirs)[] texts = [
			("a\nb\nc\n", "a\nx\ny\nc\n", "a\nx\nz\nc\n"),
			("a\r\nb\r\n", "a\r\nours\r\n", "a\r\ntheirs\r\n"),
			("a\nb", "a\nours", "a\ntheirs"),
			("", "ours\n", "theirs\n"),
			("1\n2\n3\n4\n5\n6\n7\n8\n9\n", "1\no\n3\n4\n5\n6\n7\no\n9\n", "1\nt\n3\n4\n5\n6\n7\nt\n9\n"),
		];
		Create();
		workspace.DoInstalled("work", "config", "merge.conflictStyle", style);
		Commit("Base", [.. texts.Select(text => text.Base)]);
		workspace.DoInstalled("work", "switch", "-qc", "topic");
		Commit("Theirs", [.. texts.Select(text => text.Theirs)]);
		workspace.DoInstalled("work", "switch", "-q", "main");
		Commit("Ours", [.. texts.Select(text => text.Ours)]);
		Assert.Equal(1, workspace.Run("work", ["merge", "topic"]).Code);
		for (int i = 0; i < texts.Length; i++) {
			workspace.Write("base", texts[i].Base);
			workspace.Write("ours", texts[i].Ours);
			workspace.Write("theirs", texts[i].Theirs);
			string[] styles = style == "merge" ? [] : ["--" + style];
			string expected = workspace.RunInstalled("", ["merge-file", "-p", "-q", .. styles, "-L", "HEAD", "-L", "base", "-L", "topic", "ours", "base", "theirs"]).Text;
			string text = string.Join('\n', workspace.Read("work/" + Name(i)).Split('\n').Select(line => line.StartsWith("|||||||") ? "||||||| base" + (line.EndsWith('\r') ? "\r" : "") : line));
			Assert.Equal(expected, text);
		}
	}
}
