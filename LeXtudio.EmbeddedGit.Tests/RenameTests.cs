namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>Merges where a side has renamed files, which NGit's own merge does not see.</summary>
public sealed class RenameTests : ComparingTests
{
	const string Start = """
		write long.txt "1\n2\n3\n4\n5\n6\n7\n8\n9"
		write empty.txt ""
		real add .
		real commit -qm Long
		real checkout -qb topic
		""" + "\n";
	const string Back = "real commit -qam Theirs\nreal checkout -q main\n";
	const string End = "real commit -qam Ours\nmerge --no-edit topic\nls-files --unmerged -z\nstatus --porcelain=v2 -z\ndiff HEAD";

	[Theory]
	[InlineData("real mv long.txt moved.txt\n", "write long.txt \"1\\n2\\nthree\\n4\\n5\\n6\\n7\\n8\\n9\"\n")]
	[InlineData("write long.txt \"1\\n2\\nthree\\n4\\n5\\n6\\n7\\n8\\n9\"\n", "real mv long.txt moved2.txt\n")]
	[InlineData("real mv long.txt moved.txt\nwrite moved.txt \"1\\n2\\nt\\n4\\n5\\n6\\n7\\n8\\n9\"\n", "write long.txt \"1\\n2\\n3\\n4\\n5\\n6\\n7\\n8\\nn\"\n")]
	[InlineData("real mv long.txt moved.txt\nwrite moved.txt \"1\\n2\\nt\\n4\\n5\\n6\\n7\\n8\\n9\"\n", "write long.txt \"1\\n2\\no\\n4\\n5\\n6\\n7\\n8\\n9\"\n")]
	[InlineData("real mv long.txt moved.txt\n", "real mv long.txt moved.txt\nwrite moved.txt \"1\\n2\\no\\n4\\n5\\n6\\n7\\n8\\n9\"\n")]
	[InlineData("real mv long.txt theirs.txt\n", "real mv long.txt ours.txt\n")]
	[InlineData("real mv long.txt moved.txt\n", "real rm -q long.txt\n")]
	[InlineData("real rm -q long.txt\n", "real mv long.txt moved.txt\n")]
	[InlineData("real mv long.txt moved.txt\n", "write moved.txt other\nreal add .\n")]
	[InlineData("real mv empty.txt moved.txt\n", "real rm -q empty.txt\n")]
	public void MergesRenamedFiles(string theirs, string ours) => Compare(Start + theirs + Back + ours + End);

	/// <summary>Both sides have merged each other's first commit, which gives two bases.</summary>
	[Theory]
	[InlineData("write a.txt ours", "write b.txt theirs")]
	[InlineData("write a.txt ours", "write a.txt theirs")]
	[InlineData("real config merge.conflictstyle diff3", "write a.txt theirs\nreal config merge.conflictstyle diff3")]
	public void MergesWithTwoBases(string ours, string theirs) => Compare($"""
		real checkout -qb topic
		write b.txt first
		real commit -qam B
		real branch b
		real checkout -q main
		write a.txt first
		real commit -qam A
		real branch a
		real merge -q -m Cross b
		write a.txt "first\nmain"
		{ours}
		real commit -qam Ours
		real checkout -q topic
		real merge -q -m Cross a
		{theirs}
		write c.txt c
		real add .
		real commit -qam Theirs
		real checkout -q main
		merge --no-edit topic
		ls-files --unmerged -z
		diff HEAD
		""");
}
