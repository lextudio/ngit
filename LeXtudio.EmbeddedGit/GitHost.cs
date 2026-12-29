using System.Net;

namespace LeXtudio.EmbeddedGit;

/// <summary>How far a long command is.</summary>
/// <param name="Name">The repository or submodule.</param>
/// <param name="Phase">"receive", "resolve", "files" or "send".</param>
/// <param name="Bytes">What has come or gone, or 0 where nobody counts.</param>
public readonly record struct GitProgress(string Name, string Phase, long Done, long Total, long Bytes);

/// <summary>What a command needs from its caller. All functions are called on the thread of the command.</summary>
public class GitHost
{
	static readonly HttpClient sharedClient = new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = Timeout.InfiniteTimeSpan };

	/// <summary>The folder with .gitconfig, or null for the user's own.</summary>
	public string? HomeFolder { get; init; }
	/// <summary>The output gets colors, and a log without a limit ends after a while.</summary>
	public bool IsTerminal { get; init; }
	public HttpClient Client { get; init; } = sharedClient;

	/// <summary>The standard input, for the commands that want it, such as <c>commit -F -</c>. They read it to its end.</summary>
	public Stream? Input { get; init; }
	/// <summary>Gets the output in parts, and whether it is that for errors.</summary>
	public Action<string, bool>? Write { get; init; }
	public Action<GitProgress>? Progress { get; init; }
	/// <summary>Asked once when a server wants to know who the user is: the user's name and a password or token, or null.</summary>
	public Func<Uri, NetworkCredential?>? GetCredential { get; init; }
}
