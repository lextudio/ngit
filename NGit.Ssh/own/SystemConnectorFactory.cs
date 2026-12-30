using System;
using System.IO.Pipes;
using System.Net.Sockets;
using NGit.Transport.Sshd.Agent;
using Sharpen;

namespace NGit.Internal.Transport.Sshd.Agent;

/// <summary>The agent of OpenSSH: over a socket of Unix, whose path is in SSH_AUTH_SOCK, or over a pipe of Windows.</summary>
public sealed class SystemConnectorFactory : ConnectorFactory {
	private const string pipes = @"\\.\pipe\", variable = "SSH_AUTH_SOCK";

	private sealed class Descriptor(string agent, string name) : ConnectorFactory.ConnectorDescriptor {
		public string GetIdentityAgent() => agent;
		public string GetDisplayName() => name;
	}

	private static readonly Descriptor one = OperatingSystem.IsWindows() ? new(pipes + "openssh-ssh-agent", "OpenSSH agent") : new(variable, "ssh-agent");

	/// <param name="identityAgent">IdentityAgent of the configuration: a path, "SSH_AUTH_SOCK" or "$NAME".</param>
	public Connector Create(string identityAgent, File homeDir) {
		string address = identityAgent switch {
			null or "" or variable => NGit.Util.SystemReader.GetInstance().Getenv(variable),
			['$', .. var name] => NGit.Util.SystemReader.GetInstance().Getenv(name.Trim('{', '}')),
			_ => identityAgent,
		};
		return new SystemConnector(string.IsNullOrEmpty(address) && OperatingSystem.IsWindows() ? one.GetIdentityAgent() : address);
	}

	public bool IsSupported() => true;
	public string GetName() => "system";
	public Collection<ConnectorFactory.ConnectorDescriptor> GetSupportedConnectors() => Collections.Singleton<ConnectorFactory.ConnectorDescriptor>(one);
	public ConnectorFactory.ConnectorDescriptor GetDefaultConnector() => one;

	private sealed class SystemConnector(string address) : AbstractConnector {
		private System.IO.Stream agent;

		public override bool Connect() {
			if (agent != null) return true;
			if (string.IsNullOrEmpty(address)) return false;
			try {
				agent = Open();
				return true;
			} catch (System.Exception e) when (e is System.IO.IOException or System.Net.Sockets.SocketException or System.TimeoutException or UnauthorizedAccessException or ArgumentException) {
				return false; // There is none.
			}
		}

		private System.IO.Stream Open() {
			if (address.Replace('/', '\\') is var name && name.StartsWith(pipes, StringComparison.OrdinalIgnoreCase)) {
				NamedPipeClientStream pipe = new(".", name[pipes.Length..], PipeDirection.InOut);
				try {
					pipe.Connect(500);
					return pipe;
				} catch {
					pipe.Dispose();
					throw;
				}
			}
			System.Net.Sockets.Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
			try {
				socket.Connect(new UnixDomainSocketEndPoint(address));
				return new NetworkStream(socket, ownsSocket: true);
			} catch {
				socket.Dispose();
				throw;
			}
		}

		public override byte[] Rpc(byte command, byte[] message) {
			PrepareMessage(command, message);
			agent.Write(message);
			agent.Flush();
			byte[] length = new byte[4];
			agent.ReadExactly(length);
			byte[] answer = new byte[ToLength(command, length)];
			agent.ReadExactly(answer);
			return answer;
		}

		public override void Close() {
			agent?.Dispose();
			agent = null;
		}
	}
}
