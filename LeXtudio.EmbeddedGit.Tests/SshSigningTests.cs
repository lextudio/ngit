using System.Diagnostics;
using NGit.Api;
using NGit.Signing.Ssh;

namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>SSH signatures of NGit against those of the installed git, which makes and checks them with ssh-keygen.</summary>
public sealed partial class SshTests
{
	string? agentBefore;
	bool agentChanged;

	void ForgetSigning()
	{
		NGit.Signers.Set(NGit.GpgConfig.GpgFormat.SSH, null);
		NGit.SignatureVerifiers.Set(NGit.GpgConfig.GpgFormat.SSH, null);
		if (agentChanged)
			Environment.SetEnvironmentVariable("SSH_AUTH_SOCK", agentBefore);
	}

	/// <summary>A repository "one" that signs with SSH and has the lines of the file "allowed" for those who are trusted.</summary>
	Git MakeSigningRepository(string signingKey, params string[] allowed)
	{
		work.Create("one");
		work.DoInstalled("one", "init", "-q");
		work.Write("allowed", string.Concat(allowed.Select(line => line + "\n")));
		foreach (var (name, value) in new[] { ("gpg.format", "ssh"), ("user.signingKey", signingKey), ("user.name", "Ada"), ("user.email", "ada@example.com"), ("gpg.ssh.allowedSignersFile", At("allowed")) })
			work.DoInstalled("one", "config", name, value);
		NGit.Signers.Set(NGit.GpgConfig.GpgFormat.SSH, new SshSignerFactory().Create());
		NGit.SignatureVerifiers.Set(NGit.GpgConfig.GpgFormat.SSH, new SshSignatureVerifierFactory().Create());
		return Git.Open(new Sharpen.File(At("one")));
	}

	string PublicKey(string name) => work.Read(name + ".pub").Trim();
	string Trusted(string name, string options = "") => $"ada@example.com {options}{PublicKey(name)}";

	CommitCommand Commit(Git git) =>
		git.Commit().SetAllowEmpty(true).SetMessage("Signed").SetAuthor("Ada", "ada@example.com").SetCommitter("Ada", "ada@example.com").SetSign(true).SetCredentialsProvider(asker);

	static NGit.SignatureVerifier.SignatureVerification Verify(Git git, string name = "HEAD") =>
		Assert.Single(git.VerifySignature().AddName(name).Call().Values().ToArray(Array.Empty<VerificationResult>())).GetVerification();

	/// <summary>Both take the signature of the object.</summary>
	void AssertGood(Git git, string name)
	{
		var (code, text) = work.RunInstalled("one", [name == "HEAD" ? "verify-commit" : "verify-tag", name]);
		Assert.True(code == 0, text);
		Assert.Contains("Good \"git\" signature for ada@example.com", text);
		var result = Verify(git, name);
		Assert.True(result.Verified(), result.ToString());
		Assert.False(result.Expired());
		Assert.Equal("ada@example.com", result.KeyUser());
	}

	[Theory]
	[InlineData("ed25519", ""), InlineData("ed25519", "open sesame"), InlineData("rsa", ""), InlineData("ecdsa", "")]
	public void Git_and_NGit_take_the_SSH_signatures_of_each_other(string type, string passphrase)
	{
		MakeKey("key", passphrase, type);
		using Git git = MakeSigningRepository(At("key"), Trusted("key"));
		if (passphrase != "")
			asker.Passwords = [passphrase, passphrase];
		Commit(git).Call();
		git.Tag().SetName("v1").SetMessage("One").SetSigned(true).SetTagger(new NGit.PersonIdent("Ada", "ada@example.com")).SetCredentialsProvider(asker).Call();
		AssertGood(git, "HEAD");
		AssertGood(git, "v1");

		if (passphrase == "") { // Else the installed git would ask for it.
			work.DoInstalled("one", "commit", "-q", "--allow-empty", "-S", "-m", "By git");
			work.DoInstalled("one", "tag", "-s", "-m", "By git", "v2");
			AssertGood(git, "HEAD");
			AssertGood(git, "v2");
		}

		// The same signature under another message.
		string changed = work.DoInstalled("one", "cat-file", "commit", "HEAD").Replace("ada@example.com", "eve@example.com");
		string id = work.RunInstalled("one", ["hash-object", "-t", "commit", "-w", "--stdin"], changed).Text.Trim();
		Assert.False(Verify(git, id).Verified());
	}

	[Theory]
	[InlineData("unknown"), InlineData("expired"), InlineData("revoked by a list"), InlineData("revoked by a KRL")]
	public void A_key_that_is_not_trusted_makes_no_good_signature(string why)
	{
		MakeKey("key");
		MakeKey("other");
		using Git git = MakeSigningRepository(At("key"), why switch {
			"unknown" => Trusted("other"),
			"expired" => Trusted("key", "valid-before=\"20200101\" "),
			_ => Trusted("key"),
		});
		if (why == "revoked by a list")
			work.Write("revoked", PublicKey("key") + "\n");
		else if (why == "revoked by a KRL")
			RunTool(Tool("ssh-keygen"), "-q", "-k", "-f", At("revoked"), At("key.pub"));
		if (why.StartsWith("revoked"))
			work.DoInstalled("one", "config", "gpg.ssh.revocationFile", At("revoked"));
		Commit(git).Call();

		var (code, text) = work.RunInstalled("one", ["verify-commit", "HEAD"]);
		Assert.True(code != 0, text);
		var result = Verify(git);
		Assert.False(result.Verified(), result.ToString());
		Assert.Equal(why == "expired", result.Expired());
		if (why.StartsWith("revoked"))
			Assert.Contains("revoked", result.Message());
	}

	[Fact]
	public void A_certificate_signs()
	{
		MakeKey("ca");
		MakeKey("key");
		RunTool(Tool("ssh-keygen"), "-q", "-s", At("ca"), "-I", "ada", "-n", "ada@example.com", At("key.pub"));
		using Git git = MakeSigningRepository(At("key-cert.pub"), $"*@example.com cert-authority {PublicKey("ca")}");
		Commit(git).Call();
		AssertGood(git, "HEAD");
		work.DoInstalled("one", "commit", "-q", "--allow-empty", "-S", "-m", "By git");
		AssertGood(git, "HEAD");
	}

	[Theory]
	[InlineData("literal"), InlineData("file"), InlineData("command")]
	public void A_key_of_the_agent_signs(string how)
	{
		Assert.SkipWhen(OperatingSystem.IsWindows() && windows == null, "The agent of Windows was not set up for this.");
		Assert.SkipWhen(OperatingSystem.IsWindows() && how == "command", "The command is one of a Unix shell.");
		MakeKey("key");
		if (windows == null) {
			string socket = Path.Combine(Path.GetTempPath(), $"ngit-{Environment.ProcessId}-sign-{how}");
			Start("ssh-agent", "-D", "-a", socket);
			WaitFor(() => System.IO.File.Exists(socket));
			agentBefore = Environment.GetEnvironmentVariable("SSH_AUTH_SOCK");
			agentChanged = true;
			Environment.SetEnvironmentVariable("SSH_AUTH_SOCK", socket);
		}
		RunTool(Tool("ssh-add"), "-q", At("key"));
		try {
			System.IO.File.Move(At("key"), At("away"));
			using Git git = MakeSigningRepository(how switch { "literal" => "key::" + PublicKey("key"), "file" => At("key.pub"), _ => "" }, Trusted("key"));
			if (how == "command") {
				work.DoInstalled("one", "config", "--unset", "user.signingKey");
				work.DoInstalled("one", "config", "gpg.ssh.defaultKeyCommand", "ssh-add -L");
			}
			Commit(git).Call();
			AssertGood(git, "HEAD");
			Assert.Empty(asker.Asked);
		} finally {
			if (windows != null)
				RunTool(Tool("ssh-add"), "-q", "-d", At("key.pub"));
		}
	}
}
