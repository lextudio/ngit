namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>What somebody types in a terminal, with all that it says.</summary>
public sealed class EverydayTests : ComparingTests
{
	[Theory]
	[InlineData("write a.txt \"one\\n2\\nthree\\nfour\"\ncommit -am Changed\nwrite new.txt new\nadd .\nstatus\ncommit -m \"New file\"\nrm gone.txt\ncommit -m Gone\nreal mv b.txt c.txt\ncommit -m Moved\ncommit --amend -m \"Moved it\"")]
	[InlineData("branch topic\nbranch\nswitch topic\nwrite a.txt x\nswitch main\ncheckout main -- a.txt\ncheckout a.txt\nswitch -c third\nbranch -v\nbranch -d topic\nswitch main\nbranch -d third\ncheckout nothing")]
	[InlineData("write a.txt x\nadd a.txt\nreset a.txt\nrestore a.txt\nadd nothing\nadd ignored.log\nrestore --staged a.txt\nreset --hard\nreset --soft HEAD\nlog\nshow\nlog --oneline\nlog --stat")]
	[InlineData("real checkout -qb topic\nwrite a.txt theirs\ncommit -qam Theirs\nswitch main\nmerge topic\nmerge topic\ntag v1\ntag\nshow v1 --stat")]
	[InlineData("real checkout -qb topic\nwrite a.txt theirs\nreal commit -qam Theirs\nreal checkout -q main\nwrite b.txt ours\nreal commit -qam Ours\nmerge topic\nlog --oneline -n 1\nshow --stat HEAD")]
	[InlineData("real update-ref refs/remotes/origin/topic HEAD\nreal config remote.origin.url x\nreal config remote.origin.fetch +refs/heads/*:refs/remotes/origin/*\nswitch topic\ncommit --allow-empty -m Next\nswitch main\nswitch topic\nstatus\nbranch -v\nbranch -a -v\nbranch -r\ncheckout main -- a.txt\nwrite a.txt x\ncheckout main a.txt")]
	[InlineData("remote -v\nremote add origin https://example.com/r.git\nremote -v\nremote add origin x\nremote get-url origin\nremote remove origin\nremote\nconfig user.name\nconfig core.nothing\ncommit -m Nothing")]
	public void SaysTheSame(string commands) => Compare(commands);
}
