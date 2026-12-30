using Renci.SshNet;
using Renci.SshNet.Common;
using Sharpen;

namespace NGit.Transport.Sshnet;

/// <summary>A connection on which NGit runs commands. SFTP takes another one, because SSH.NET cannot open it on this.</summary>
sealed class SshSession(Func<Connected<SshClient>> open, Func<Connected<SftpClient>> openSftp) : RemoteSession
{
	Connected<SshClient>? connected;

	/// <summary>Connects for commands. A session for SFTP does not need that.</summary>
	public SshClient Connect() => (connected ??= open()).Client;

	/// <param name="timeout">Without use here: the time for connecting counts for each answer of the server.</param>
	public Sharpen.Process Exec(string commandName, int timeout)
	{
		SshCommand command = Connect().CreateCommand(commandName);
		try {
			return new RemoteProcess(command, command.ExecuteAsync());
		} catch (Exception e) {
			command.Dispose();
			if (Wire.IsOfConnection(e))
				throw new IOException(e.Message, e);
			throw;
		}
	}

	public FtpChannel GetFtpChannel() => new SftpChannel(openSftp);

	public void Disconnect()
	{
		connected?.Dispose();
		connected = null;
	}
}

sealed class RemoteProcess : Sharpen.Process
{
	readonly SshCommand command;
	readonly Task end;
	readonly InputStream output, errors;
	readonly OutputStream input;

	public RemoteProcess(SshCommand command, Task end) : base(null)
	{
		(this.command, this.end) = (command, end);
		_ = end.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted); // Nobody may wait for it.
		output = new NetInputStream(new Wire(command.OutputStream));
		errors = new NetInputStream(new Wire(command.ExtendedOutputStream));
		input = new NetOutputStream(new Wire(command.CreateInputStream()));
	}

	public override InputStream GetInputStream() => output;
	public override InputStream GetErrorStream() => errors;
	public override OutputStream GetOutputStream() => input;

	public override int WaitFor()
	{
		((IAsyncResult)end).AsyncWaitHandle.WaitOne();
		return ExitValue();
	}

	public override bool WaitFor(long time, TimeUnit unit) => ((IAsyncResult)end).AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(Math.Clamp(unit.ToMillis(time), 0, int.MaxValue)));

	public override int ExitValue() => end.IsCompleted ? command.ExitStatus ?? -1 : throw new IllegalThreadStateException();

	public override void Destroy() => command.Dispose();
}

/// <summary>A stream of SSH.NET. What ends the connection is an <see cref="IOException"/>, which NGit expects.</summary>
sealed class Wire(System.IO.Stream of) : System.IO.Stream
{
	public static bool IsOfConnection(Exception e) => e is SshException or System.Net.Sockets.SocketException or ObjectDisposedException;

	static T Try<T>(Func<T> body)
	{
		try {
			return body();
		} catch (Exception e) when (IsOfConnection(e)) {
			throw new IOException(e.Message, e);
		}
	}

	public override bool CanRead => of.CanRead;
	public override bool CanWrite => of.CanWrite;
	public override bool CanSeek => false;
	public override long Length => throw new NotSupportedException();
	public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
	public override int Read(byte[] buffer, int offset, int count) => Try(() => of.Read(buffer, offset, count));
	public override void Write(byte[] buffer, int offset, int count) => Try(() => { of.Write(buffer, offset, count); return 0; });
	public override void Flush() => Try(() => { of.Flush(); return 0; });
	public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
	public override void SetLength(long value) => throw new NotSupportedException();

	protected override void Dispose(bool disposing)
	{
		if (disposing) {
			try {
				of.Dispose();
			} catch (Exception e) when (IsOfConnection(e)) {
				// The connection has ended before.
			}
		}
		base.Dispose(disposing);
	}
}
