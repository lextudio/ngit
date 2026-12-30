using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using NGit.Api;
using NGit.Lfs;
using File = System.IO.File;

namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>Git LFS of NGit against that of the machine, which most installations of git have.</summary>
public sealed class LfsTests : IDisposable
{
	readonly Workspace work = new();
	readonly LfsServer server = new();

	public LfsTests()
	{
		Assert.SkipWhen(work.RunInstalled("", ["lfs", "version"]).Code != 0, "There is no git-lfs.");
		BuiltinLFS.Register();
		work.DoInstalled("", "init", "-q", "--bare", "served");
		File.AppendAllText(Path.Combine(work.Home, ".gitconfig"), $"[lfs]\n\turl = {server.Address}/info/lfs\n[filter \"lfs\"]\n\tclean = git-lfs clean -- %f\n\tsmudge = git-lfs smudge -- %f\n\tprocess = git-lfs filter-process\n\trequired = true\n");
	}

	public void Dispose()
	{
		server.Dispose();
		work.Dispose();
	}

	byte[] MakeFile(string name, int size)
	{
		byte[] bytes = RandomNumberGenerator.GetBytes(size);
		File.WriteAllBytes(Path.Combine(work.Root, name), bytes);
		return bytes;
	}

	void UseBuiltin(NGit.Repository repository)
	{
		var config = repository.GetConfig();
		config.SetBoolean("filter", "lfs", "useJGitBuiltin", true);
		config.SetBoolean("filter", "lfs", "required", true);
		config.SetString("lfs", null, "url", server.Address + "/info/lfs");
		config.SetString("user", null, "name", "Ada");
		config.SetString("user", null, "email", "ada@example.com");
		config.Save();
	}

	[Fact]
	public void The_installed_git_takes_what_NGit_pushes()
	{
		using Git git = Git.Init().SetDirectory(new Sharpen.File(Path.Combine(work.Root, "one"))).SetInitialBranch("main").Call();
		UseBuiltin(git.GetRepository());
		work.Write("one/.gitattributes", "*.bin filter=lfs diff=lfs merge=lfs -text\n");
		byte[] first = MakeFile("one/first.bin", 300_000);
		git.Add().AddFilepattern(".").Call();
		git.Commit().SetMessage("Big files").Call();
		Assert.True(git.Status().Call().IsClean());
		string id = Convert.ToHexStringLower(SHA256.HashData(first));
		Assert.Equal($"version https://git-lfs.github.com/spec/v1\noid sha256:{id}\nsize 300000\n", work.DoInstalled("one", "cat-file", "blob", "HEAD:first.bin"));

		git.Push().SetRemote(Path.Combine(work.Root, "served")).Add("main").Call();
		Assert.Equal(first, server.Objects[id]);
		work.DoInstalled("", "clone", "-q", "-b", "main", "served", "two");
		Assert.Equal(first, File.ReadAllBytes(Path.Combine(work.Root, "two/first.bin")));
		Assert.Equal("", work.DoInstalled("two", "status", "--porcelain"));
	}

	[Fact]
	public void NGit_takes_what_the_installed_git_pushes()
	{
		work.Create("one");
		work.DoInstalled("one", "init", "-q");
		work.DoInstalled("one", "lfs", "install", "--local");
		work.DoInstalled("one", "lfs", "track", "*.bin");
		byte[] first = MakeFile("one/first.bin", 300_000);
		work.DoInstalled("one", "add", ".");
		work.DoInstalled("one", "commit", "-q", "-m", "Big file");
		work.DoInstalled("one", "push", "-q", "../served", "main");

		using Git git = Git.Init().SetDirectory(new Sharpen.File(Path.Combine(work.Root, "two"))).SetInitialBranch("main").Call();
		UseBuiltin(git.GetRepository());
		git.RemoteAdd().SetName("origin").SetUri(new(Path.Combine(work.Root, "served"))).Call();
		git.Pull().SetRemote("origin").SetRemoteBranchName("main").Call();
		Assert.Equal(first, File.ReadAllBytes(Path.Combine(work.Root, "two/first.bin")));
		Assert.True(git.Status().Call().IsClean());

		// What the server does not have ends the checkout with its words.
		File.Delete(Path.Combine(work.Root, "two/first.bin"));
		Directory.Delete(Path.Combine(work.Root, "two/.git/lfs"), recursive: true);
		server.Objects.Clear();
		Exception? failure = Assert.ThrowsAny<Exception>(() => git.Checkout().AddPath("first.bin").Call());
		var said = new StringBuilder();
		for (; failure != null; failure = failure.InnerException)
			said.AppendLine(failure.Message);
		Assert.Contains("404", said.ToString());
	}

	/// <summary>A server of the batch API with the "basic" transfer, which keeps the objects in memory.</summary>
	sealed class LfsServer : IDisposable
	{
		readonly HttpListener listener = new();
		public string Address { get; }
		public System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Objects { get; } = new();

		public LfsServer()
		{
			using (var free = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0)) {
				free.Start();
				Address = $"http://localhost:{((IPEndPoint)free.LocalEndpoint).Port}";
			}
			listener.Prefixes.Add(Address + "/");
			listener.Start();
			_ = Serve();
		}

		async Task Serve()
		{
			try {
				while (true)
					Answer(await listener.GetContextAsync());
			} catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) {
				// The test is over.
			}
		}

		void Answer(HttpListenerContext context)
		{
			var body = new MemoryStream();
			context.Request.InputStream.CopyTo(body);
			string path = context.Request.Url!.AbsolutePath, id = path[(path.LastIndexOf('/') + 1)..];
			byte[] answer = [];
			if (path == "/info/lfs/objects/batch") {
				answer = Encoding.UTF8.GetBytes(Batch(JsonNode.Parse(body.ToArray())!).ToJsonString());
				context.Response.ContentType = "application/vnd.git-lfs+json";
			} else if (path != "/objects/" + id)
				context.Response.StatusCode = 404;
			else if (context.Request.HttpMethod == "PUT")
				Objects[id] = body.ToArray();
			else if (Objects.TryGetValue(id, out byte[]? bytes))
				answer = bytes;
			else
				context.Response.StatusCode = 404;
			context.Response.Close(answer, willBlock: true);
		}

		JsonObject Batch(JsonNode request)
		{
			string operation = (string)request["operation"]!;
			var all = new JsonArray();
			foreach (JsonNode? one in request["objects"]!.AsArray()) {
				string id = (string)one!["oid"]!;
				var answer = new JsonObject { ["oid"] = id, ["size"] = (long)one["size"]! };
				if (operation == "download" && !Objects.ContainsKey(id))
					answer["error"] = new JsonObject { ["code"] = 404, ["message"] = "It is not here" };
				else if (operation == "download" || !Objects.ContainsKey(id))
					answer["actions"] = new JsonObject { [operation] = new JsonObject { ["href"] = $"{Address}/objects/{id}", ["header"] = new JsonObject { ["X-Test"] = "yes" } } };
				all.Add((JsonNode)answer);
			}
			return new() { ["transfer"] = "basic", ["objects"] = all };
		}

		public void Dispose() => listener.Close();
	}
}
