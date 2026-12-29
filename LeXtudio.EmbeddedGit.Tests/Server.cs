using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace LeXtudio.EmbeddedGit.Tests;

/// <summary>The repositories of a folder over HTTP, by the installed git's http-backend.</summary>
sealed class Server : IDisposable
{
	readonly HttpListener listener = new();
	readonly string folder;

	/// <summary>If set, the user "ada" must have this password.</summary>
	public string? Password { get; set; }
	/// <summary>Repositories that have another name now.</summary>
	public Dictionary<string, string> Renamed { get; } = [];
	public string Address { get; }

	public Server(string folder)
	{
		this.folder = folder;
		using (var probe = new TcpListener(IPAddress.Loopback, 0)) {
			probe.Start();
			Address = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}/";
		}
		listener.Prefixes.Add(Address);
		listener.Start();
		_ = Listen();
	}

	async Task Listen()
	{
		while (listener.IsListening) {
			HttpListenerContext context;
			try {
				context = await listener.GetContextAsync();
			} catch (Exception) {
				return; // Closed.
			}
			_ = Task.Run(() => Answer(context));
		}
	}

	async Task Answer(HttpListenerContext context)
	{
		try {
			string expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("ada:" + Password));
			if (Password != null && context.Request.Headers["Authorization"] != expected) {
				context.Response.StatusCode = 401;
				return;
			}
			string path = context.Request.Url!.PathAndQuery, name = path.Split('/')[1];
			if (Renamed.TryGetValue(name, out string? newName)) {
				context.Response.StatusCode = 301;
				context.Response.RedirectLocation = Address + newName + path[(name.Length + 1)..];
				return;
			}
			using var body = new MemoryStream();
			await context.Request.InputStream.CopyToAsync(body);
			var start = new ProcessStartInfo("git", "http-backend") { RedirectStandardInput = true, RedirectStandardOutput = true };
			start.Environment["GIT_PROJECT_ROOT"] = folder;
			start.Environment["GIT_HTTP_EXPORT_ALL"] = "1";
			start.Environment["PATH_INFO"] = context.Request.Url.AbsolutePath;
			start.Environment["QUERY_STRING"] = context.Request.Url.Query.TrimStart('?');
			start.Environment["REQUEST_METHOD"] = context.Request.HttpMethod;
			start.Environment["CONTENT_TYPE"] = context.Request.ContentType ?? "";
			start.Environment["CONTENT_LENGTH"] = body.Length.ToString();
			start.Environment["HTTP_CONTENT_ENCODING"] = context.Request.Headers["Content-Encoding"] ?? "";
			start.Environment["REMOTE_USER"] = "ada"; // Whoever is known may push.
			using Process process = Process.Start(start)!;
			Task write = process.StandardInput.BaseStream.WriteAsync(body.ToArray()).AsTask().ContinueWith(_ => process.StandardInput.Close());
			using var output = new MemoryStream();
			await process.StandardOutput.BaseStream.CopyToAsync(output);
			await write;
			byte[] all = output.ToArray();
			int end = all.AsSpan().IndexOf("\r\n\r\n"u8);
			foreach (string line in Encoding.ASCII.GetString(all, 0, end).Split("\r\n")) {
				string[] parts = line.Split(": ", 2);
				if (parts[0] == "Status")
					context.Response.StatusCode = int.Parse(parts[1].Split(' ')[0]);
				else
					context.Response.Headers[parts[0]] = parts[1];
			}
			await context.Response.OutputStream.WriteAsync(all.AsMemory(end + 4));
		} catch (Exception e) {
			Console.Error.WriteLine(e);
			context.Response.StatusCode = 500;
		} finally {
			try {
				context.Response.Close();
			} catch (Exception) { } // The client has given up.
		}
	}

	public void Dispose() => listener.Close();
}
