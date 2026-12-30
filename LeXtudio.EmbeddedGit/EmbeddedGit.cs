using System.Net;
using NGit.Transport;
using NGit.Transport.Http;
using NGit.Util;

namespace LeXtudio.EmbeddedGit;

/// <summary>Runs commands of git in this process. No git needs to be installed.</summary>
public static class EmbeddedGit
{
	/// <summary>NGit has settings for all of the process: the folder of the user, and who makes the connections.</summary>
	static readonly Lock isRunning = new();

	/// <summary>Runs one command on this thread, after those of other threads, and gives its exit code.</summary>
	/// <param name="folder">Where to run. The process's own current directory does not matter.</param>
	/// <param name="arguments">What follows "git".</param>
	/// <param name="host">Gets the output and makes the requests.</param>
	/// <param name="cancellationToken">Ends a transfer. Then there is an exception.</param>
	public static int Run(string folder, IEnumerable<string> arguments, GitHost host, CancellationToken cancellationToken = default)
	{
		string[] values = [.. arguments];
		lock (isRunning) {
			cancellationToken.ThrowIfCancellationRequested();
			using var run = new Run(host, cancellationToken);
			Settings.Use(host.HomeFolder);
			HttpConnectionFactory connections = HttpTransport.GetConnectionFactory();
			HttpTransport.SetConnectionFactory(new ConnectionFactory(run));
			int code;
			try {
				using var command = new Command(run, host, Path.GetFullPath(folder));
				code = command.Execute(values);
			} finally {
				// Others in this process use NGit too, and this factory knows only what a command asks.
				HttpTransport.SetConnectionFactory(connections);
			}
			run.Failure?.Throw();
			cancellationToken.ThrowIfCancellationRequested();
			return code;
		}
	}
}

/// <summary>Where NGit finds the user's settings. It starts no other program for them.</summary>
sealed class Settings : SystemReader.Delegate
{
	Settings(SystemReader system) : base(system) { }

	static readonly SystemReader system = SystemReader.GetInstance();
	static readonly Sharpen.File userFolder = FS.DETECTED.UserHome();

	public static void Use(string? home)
	{
		FS files = FS.DETECTED;
		files.SetUserHome(home == null ? userFolder : new(home));
		files.SetGitSystemConfig(null);
		if (files is FS_POSIX posix)
			posix.SetUmask(0x12); // 022. It would ask a shell.
		SetInstance(new Settings(system));
	}

	public override string Getenv(string variable) => variable.StartsWith("GIT_") || variable.StartsWith("XDG_") ? null : base.Getenv(variable);
	public override NGit.Storage.File.FileBasedConfig OpenSystemConfig(NGit.Config parent, FS files) => new Nothing(parent, files);
	public override NGit.Storage.File.FileBasedConfig OpenJGitConfig(NGit.Config parent, FS files) => new Nothing(parent, files);
	public override NGit.Storage.File.FileBasedConfig OpenUserConfig(NGit.Config parent, FS files) => new(parent, new Sharpen.File(files.UserHome(), ".gitconfig"), files);

	sealed class Nothing(NGit.Config parent, FS files) : NGit.Storage.File.FileBasedConfig(parent, null, files)
	{
		public override void Load() { }
		public override void Save() { }
		public override bool IsOutdated() => false;
	}
}
