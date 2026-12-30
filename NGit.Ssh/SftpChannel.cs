using Renci.SshNet;
using Renci.SshNet.Common;
using Renci.SshNet.Sftp;
using Sharpen;

namespace NGit.Transport.Sshnet;

/// <summary>SFTP, for addresses "sftp://".</summary>
sealed class SftpChannel(Func<Connected<SftpClient>> open) : FtpChannel
{
	Connected<SftpClient>? connected;

	SftpClient Client => connected?.Client ?? throw new FtpChannel.FtpException("SFTP is not connected", FtpChannel.FtpException.UNSPECIFIED_FAILURE);

	T Try<T>(Func<SftpClient, T> body)
	{
		try {
			return body(Client);
		} catch (SftpPathNotFoundException e) {
			throw new FtpChannel.FtpException(e.Message, FtpChannel.FtpException.NO_SUCH_FILE, e);
		} catch (SftpPermissionDeniedException e) {
			throw new FtpChannel.FtpException(e.Message, FtpChannel.FtpException.NO_PERMISSION, e);
		} catch (Exception e) when (Wire.IsOfConnection(e)) {
			throw new FtpChannel.FtpException(e.Message, FtpChannel.FtpException.UNSPECIFIED_FAILURE, e);
		}
	}

	void Do(Action<SftpClient> body) => Try(c => { body(c); return 0; });

	/// <summary>SSH.NET opens a file by the path as it is, while everything else counts from the working folder.</summary>
	static string InFolder(SftpClient client, string path) => path.StartsWith('/') ? path : $"{client.WorkingDirectory.TrimEnd('/')}/{path}";

	public void Connect(int timeout, TimeUnit unit) => connected ??= open();

	public void Disconnect()
	{
		connected?.Dispose();
		connected = null;
	}

	public bool IsConnected() => connected?.Client.IsConnected == true;
	public void Cd(string path) => Do(c => c.ChangeDirectory(path));
	public string Pwd() => Try(c => c.WorkingDirectory);
	public void Mkdir(string path) => Do(c => c.CreateDirectory(path));
	public void Rmdir(string path) => Do(c => c.DeleteDirectory(path));
	public void Rm(string path) => Do(c => c.DeleteFile(path));
	public void Rename(string from, string to) => Do(c => c.RenameFile(from, to, isPosix: true));
	public InputStream Get(string path) => new NetInputStream(new Wire(Try(c => c.OpenRead(InFolder(c, path)))));
	public OutputStream Put(string path) => new NetOutputStream(new Wire(Try(c => c.Create(InFolder(c, path)))));
	public Collection<FtpChannel.DirEntry> Ls(string path) => Try(c => Arrays.AsList([.. c.ListDirectory(path).Select(f => (FtpChannel.DirEntry)new Entry(f))]));

	sealed class Entry(ISftpFile file) : FtpChannel.DirEntry
	{
		public string GetFilename() => file.Name;
		public long GetModifiedTime() => new DateTimeOffset(file.LastWriteTimeUtc).ToUnixTimeSeconds();
		public bool IsDirectory() => file.IsDirectory;
	}
}
