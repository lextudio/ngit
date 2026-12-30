using NGit.Internal.Transport.Ssh;
using NGit.Util;

namespace NGit.Transport.Sshnet;

/// <summary>
/// Gives NGit SSH: <c>SshSessionFactory.SetInstance(new SshNetSessionFactory())</c>. It takes the place of JGit's module for Apache MINA sshd and has its rules:
/// it reads <c>~/.ssh/config</c>, checks and keeps the keys of servers in <c>known_hosts</c>, and asks the <see cref="CredentialsProvider"/> of the command.
/// </summary>
public class SshNetSessionFactory : SshSessionFactory
{
	readonly Dictionary<string, OpenSshConfigFile> configurations = [];

	/// <summary>The folder with <c>config</c>, <c>known_hosts</c> and the keys; <c>.ssh</c> in the home folder if it is not set.</summary>
	public string? SshFolder { get; init; }

	public override string GetType() => "sshnet";

	public override RemoteSession GetSession(URIish uri, CredentialsProvider credentialsProvider, FS fs, int tms)
	{
		Sharpen.File home = (fs ?? FS.DETECTED).UserHome();
		string folder = SshFolder ?? Path.Combine(home.GetPath(), SshConstants.SSH_DIR);
		OpenSshConfigFile? configuration;
		lock (configurations) {
			if (!configurations.TryGetValue(folder, out configuration))
				configurations[folder] = configuration = new(home, new(Path.Combine(folder, SshConstants.CONFIG)), GetLocalUserName());
		}
		var connector = new Connector(configuration, folder, GetLocalUserName(), credentialsProvider, tms);
		return connector.Connect(uri);
	}
}
