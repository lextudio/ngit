# LeXtudio.NGit.Ssh

SSH for [LeXtudio.NGit](https://github.com/lextudio/ngit), over [SSH.NET](https://github.com/sshnet/SSH.NET). It is a package of its own so that NGit needs no other library.

```csharp
using NGit.Transport;
using NGit.Transport.Sshnet;

SshSessionFactory.SetInstance(new SshNetSessionFactory());
```

After that NGit takes addresses such as `git@github.com:lextudio/ngit.git`, `ssh://` and `sftp://`. A program that the environment variable `GIT_SSH` names still goes first.

- **Configuration:** `~/.ssh/config` with `HostName`, `Port`, `User`, `IdentityFile`, `IdentitiesOnly`, `IdentityAgent`, `PreferredAuthentications`, `NumberOfPasswordPrompts`,
  `BatchMode`, `ConnectTimeout`, `StrictHostKeyChecking`, `UserKnownHostsFile`, `HashKnownHosts`, `HostKeyAlias` and `ProxyJump`. Another folder than `~/.ssh` is set with `SshFolder`.
- **Keys of servers** are checked with `known_hosts`, and new ones are added after a question. A changed or revoked key ends the command.
- **Signing in:** key files, an agent (`SSH_AUTH_SOCK`, or the one of Windows), passwords, and the questions of a server.
- **Questions** go to the `CredentialsProvider` of the command. Without one, a server that is not known is refused.

Not supported: `ProxyCommand` and `Include` (both are ignored), `Match` (as in JGit, the lines under it count for the `Host` above it), certificates, GSSAPI, PKCS#11, and version 2 of git's protocol, because SSH.NET cannot set the environment of a command.
On the way through a jump host, a port on the loopback interface of the machine leads to the server while the command runs.

Licensed like NGit: the Eclipse Distribution License 1.0 (BSD-3-Clause). SSH.NET is under the MIT license.
