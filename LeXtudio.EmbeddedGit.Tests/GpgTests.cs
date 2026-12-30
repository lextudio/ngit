using System.Diagnostics;
using NGit.Api;
using NGit.Gpg.Bc;
using NGit.Transport;
using Org.BouncyCastle.Bcpg.OpenPgp;

namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>Signatures of NGit against those of the installed gpg, with keys that a test makes in a folder of its own.</summary>
public sealed class GpgTests : IDisposable
{
	readonly Workspace work = new();
	readonly string home = Directory.CreateTempSubdirectory("gpg-").FullName; // The path of the agent's socket must be short.
	bool hasGpg;

	public GpgTests()
	{
		if (!OperatingSystem.IsWindows())
			File.SetUnixFileMode(home, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
	}

	public void Dispose()
	{
		NGit.Signers.Set(NGit.GpgConfig.GpgFormat.OPENPGP, null);
		NGit.SignatureVerifiers.Set(NGit.GpgConfig.GpgFormat.OPENPGP, null);
		if (hasGpg)
			RunTool("gpgconf", "--kill", "all");
		Directory.Delete(home, recursive: true);
		work.Dispose();
	}

	(int Code, string Text) RunTool(string name, params string[] arguments)
	{
		using Process process = Process.Start(new ProcessStartInfo(name, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, WorkingDirectory = work.Root, Environment = { ["GNUPGHOME"] = home, ["LC_ALL"] = "C", ["GIT_CONFIG_GLOBAL"] = Path.Combine(work.Home, ".gitconfig") } })!;
		process.StandardInput.Close();
		Task<string> errors = process.StandardError.ReadToEndAsync();
		string text = process.StandardOutput.ReadToEnd() + errors.Result;
		process.WaitForExit();
		return (process.ExitCode, text);
	}

	string Gpg(params string[] arguments)
	{
		var (code, text) = RunTool("gpg", ["--batch", "--yes", "--pinentry-mode", "loopback", .. arguments]);
		Assert.True(code == 0, text);
		return text;
	}

	void NeedGpg()
	{
		Assert.SkipWhen(OperatingSystem.IsWindows(), "The gpg of Windows has other paths.");
		try {
			hasGpg = RunTool("gpg", "--version").Code == 0;
		} catch (System.ComponentModel.Win32Exception) {
			// Skipped below.
		}
		Assert.SkipWhen(!hasGpg, "There is no gpg.");
	}

	Git MakeRepository()
	{
		work.Create("one");
		work.DoInstalled("one", "init", "-q");
		work.Write("one/a.txt", "one\n");
		work.DoInstalled("one", "add", ".");
		BouncyCastleGpg.Register(home);
		return Git.Open(new Sharpen.File(Path.Combine(work.Root, "one")));
	}

	static CommitCommand Commit(Git git, CredentialsProvider? provider = null) =>
		git.Commit().SetAllowEmpty(true).SetMessage("Signed").SetAuthor("Ada", "ada@example.com").SetCommitter("Ada", "ada@example.com").SetSign(true).SetCredentialsProvider(provider);

	static NGit.SignatureVerifier.SignatureVerification Verify(Git git, string name = "HEAD") => Assert.Single(git.VerifySignature().AddName(name).Call().Values().ToArray(Array.Empty<VerificationResult>())).GetVerification();

	[Theory]
	[InlineData("ed25519", ""), InlineData("ed25519", "open sesame"), InlineData("rsa2048", "Schlüssel"), InlineData("dsa2048", ""), InlineData("nistp256", ""), InlineData("nistp384", "x"), InlineData("nistp521", "")]
	public void Gpg_and_NGit_take_the_signatures_of_each_other(string type, string passphrase)
	{
		NeedGpg();
		Gpg("--passphrase", passphrase, "--quick-gen-key", "Ada Lovelace <ada@example.com>", type, "sign", "never");
		using Git git = MakeRepository();
		var asker = new Asker(passphrase);
		Commit(git, asker).Call();
		Assert.Equal(passphrase == "" ? 0 : 1, asker.Asked);
		git.Tag().SetName("v1").SetMessage("One").SetSigned(true).SetTagger(new NGit.PersonIdent("Ada", "ada@example.com")).SetCredentialsProvider(asker).Call();
		foreach (string[] check in new[] { new[] { "verify-commit", "HEAD" }, ["verify-tag", "v1"] }) {
			var (code, text) = RunTool("git", ["-C", "one", .. check]);
			Assert.True(code == 0, text);
			Assert.Contains("Good signature from \"Ada Lovelace <ada@example.com>\"", text);
		}

		if (passphrase == "") {
			var (signed, message) = RunTool("git", "-C", "one", "commit", "-q", "--allow-empty", "-Sada@example.com", "-m", "By gpg");
			Assert.True(signed == 0, message);
		}
		foreach (string name in new[] { "HEAD", "v1" }) {
			var result = Verify(git, name);
			Assert.True(result.Verified(), result.ToString());
			Assert.False(result.Expired());
			Assert.Equal("Ada Lovelace <ada@example.com>", result.KeyUser());
			Assert.Null(result.Message());
		}

		// The same signature under another message.
		string changed = work.DoInstalled("one", "cat-file", "commit", "HEAD").Replace("ada@example.com", "eve@example.com");
		string id = work.RunInstalled("one", ["hash-object", "-t", "commit", "-w", "--stdin"], changed).Text.Trim();
		Assert.False(Verify(git, id).Verified());
	}

	[Fact]
	public void The_named_key_or_its_part_for_signing_is_used()
	{
		NeedGpg();
		Gpg("--passphrase", "", "--quick-gen-key", "Bob <bob@example.com>", "ed25519", "cert", "never");
		string main = Fingerprints()[0];
		Gpg("--passphrase", "", "--quick-add-key", main, "ed25519", "sign", "never");
		string part = Fingerprints()[1];
		Gpg("--passphrase", "", "--quick-gen-key", "Ada <ada@example.com>", "ed25519", "sign", "never");
		using Git git = MakeRepository();
		foreach (string name in new[] { main, part, "0x" + part[^16..], part + "!", "<BOB@example.com>", "=Bob <bob@example.com>", "@example.com" }) {
			Commit(git).SetSigningKey(name).Call();
			Assert.Equal(part, Verify(git).KeyFingerprint(), ignoreCase: true);
		}
		Commit(git).Call(); // By the address of the committer.
		Assert.Equal("Ada <ada@example.com>", Verify(git).KeyUser());
		Assert.Contains("nobody", Assert.ThrowsAny<Exception>(() => Commit(git).SetSigningKey("nobody").Call()).ToString());

		// Only the exported keys, as on a device without gpg.
		File.WriteAllText(Path.Combine(work.Root, "secret.asc"), RunTool("gpg", "--batch", "--armor", "--export-secret-keys").Text);
		string other = work.Create("other");
		File.Copy(Path.Combine(work.Root, "secret.asc"), Path.Combine(other, "secring.gpg"));
		File.WriteAllText(Path.Combine(other, "pubring.gpg"), RunTool("gpg", "--batch", "--armor", "--export").Text);
		BouncyCastleGpg.Register(other);
		Commit(git).SetSigningKey(main).Call();
		Assert.True(Verify(git).Verified());
		Assert.Equal(0, RunTool("git", "-C", "one", "verify-commit", "HEAD").Code);

		// Without the keys nobody can tell.
		BouncyCastleGpg.Register(work.Create("empty"));
		Assert.False(Verify(git).Verified());
		Assert.Contains("No public key", Verify(git).Message());
	}

	string[] Fingerprints() => [.. RunTool("gpg", "--batch", "--with-colons", "--list-secret-keys").Text.Split('\n').Where(l => l.StartsWith("fpr:")).Select(l => l.Split(':')[9])];

	[Fact]
	public void A_wrong_passphrase_makes_no_commit()
	{
		NeedGpg();
		Gpg("--passphrase", "right", "--quick-gen-key", "Ada <ada@example.com>", "ed25519", "sign", "never");
		using Git git = MakeRepository();
		Assert.Contains("passphrase", Assert.ThrowsAny<Exception>(() => Commit(git, new Asker("wrong")).Call()).ToString());
		Assert.Contains("cancel", Assert.ThrowsAny<Exception>(() => Commit(git, new Asker(null)).Call()).ToString());
		Assert.NotEqual(0, work.RunInstalled("one", ["rev-parse", "--verify", "-q", "HEAD"]).Code);
	}

	// ---- the keys of JGit's tests

	static byte[] Resource(string name)
	{
		using var to = new MemoryStream();
		typeof(GpgTests).Assembly.GetManifestResourceStream("gpg/" + name)!.CopyTo(to);
		return to.ToArray();
	}

	static PgpPublicKey[] PublicKeys(string name) => [.. new PgpPublicKeyRingBundle(PgpUtilities.GetDecoderStream(new MemoryStream(Resource(name + ".asc")))).GetKeyRings().SelectMany(r => r.GetPublicKeys())];

	[Theory]
	[InlineData("rsa", "D148210FAF36468055B83D0F5A6DEB83FBC8E864", "A5E4CD2CBBE44A16E4D6EC05C2E3C3A599DC763C")]
	[InlineData("dsa-elgamal", "552286BEB2999F0A9E26A50385B90D9724001187", "CED7034A8EB5F4CE90DF99147EC33D86FCD3296C")]
	[InlineData("brainpool256", "A01BAA22A72F09A0FF0A1D4CBCE70844DD52DDD7", "C1678B7DE5F144C93B89468D5F9764ACE182ED36")]
	[InlineData("brainpool384", "2F25DB025DEBF3EA2715350209B985829B04F50A", "B6BD8B81F75AF914163D97DF8DE8F6FC64C283F8")]
	[InlineData("brainpool512", "5A484F56AB4B8B6583B6365034999F6543FAE1AE", "9133E4A7E8FC8515518DF444C3F2F247EEBBADEC")]
	[InlineData("nistp256", "FC81AECE90BCE6E54D0D637D266109783AC8DAC0", "A56DC8DB8355747A809037459B4258B8A743EAB5")]
	[InlineData("nistp384", "A1338230AED1C9C125663518470B49056C9D1733", "797A83FE041FFE06A7F4B1D32C6F4AE0F6D87ADF")]
	[InlineData("nistp521", "D91B789603EC9138AA20342A2B6DC86C81B70F5D", "FD048B2CA1919CB241DC8A2C7FA3E742EF343DCA")]
	[InlineData("secp256k1", "498B89C485489BA16B40755C0EBA580166393074", "48FFED40D018747363BDEFFDD404D1F4870F8064")]
	[InlineData("ed25519", "940D97D75C306D737A59A98EAFF1272832CEDC0B")]
	[InlineData("x25519", "A77DC8173DA6BEE126F5BD6F5A14E01200B52FCE", "636C983EDB558527BA82780B52CB5DAE011BE46B")]
	public void Keygrips_are_those_of_gpg(string name, params string[] grips) => Assert.Equal(grips, PublicKeys(name).Select(k => Convert.ToHexString(KeyGrip.Of(k))));

	[Theory]
	[InlineData("AFDA8EA10E185ACF8C0D0F8885A0EF61A72ECB11", false), InlineData("2FB05DBB70FC07CB84C13431F640CA6CEA1DBF8A", false)]
	[InlineData("66CCECEC2AB46A9735B10FEC54EDF9FD0F77BAF9", true), InlineData("F727FAB884DA3BD402B6E0F5472E108D21033124", true), InlineData("62D43D7F117F7A5E4998ECB6617EE9942D069C14", true)]
	public void Files_of_private_keys_are_read(string name, bool isProtected)
	{
		PgpPublicKey key = PublicKeys(name)[0];
		int asked = 0;
		Assert.Equal(key.KeyId, SecretKeyFile.Read(Resource(name + ".key"), key, () => { asked++; return "nonsense".ToCharArray(); }).KeyId);
		Assert.Equal(isProtected ? 1 : 0, asked);
		Assert.Throws<PgpException>(() => SecretKeyFile.Read(Resource(name + ".key"), PublicKeys("nistp256")[0], () => "nonsense".ToCharArray()));
		if (isProtected)
			Assert.Throws<PgpException>(() => SecretKeyFile.Read(Resource(name + ".key"), key, () => "other".ToCharArray()));
	}

	/// <summary>The user, who knows a passphrase, or cancels.</summary>
	sealed class Asker(string? passphrase) : CredentialsProvider
	{
		int asked;
		public int Asked => asked;

		public override bool IsInteractive() => true;
		public override bool Supports(params CredentialItem[] items) => true;

		public override bool Get(URIish uri, params CredentialItem[] items)
		{
			asked++;
			items.OfType<CredentialItem.Password>().Single().SetValue(passphrase?.ToCharArray());
			return passphrase != null;
		}
	}
}
