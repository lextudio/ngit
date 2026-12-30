# LeXtudio.NGit.Ssh

SSH for [LeXtudio.NGit](https://github.com/lextudio/ngit): the module `org.eclipse.jgit.ssh.apache` of JGit, over [SshdSharp](https://github.com/lextudio/sshd-sharp),
which is Apache MINA SSHD. Both are converted from Java to C#. It is a package of its own so that NGit needs no other library.

```csharp
using NGit.Transport;
using NGit.Transport.Sshd;

var home = new Sharpen.File(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
SshSessionFactory.SetInstance(new SshdSessionFactoryBuilder()
    .SetHomeDirectory(home)
    .SetSshDirectory(new Sharpen.File(home, ".ssh"))
    .Build(null));
```

After that NGit takes addresses such as `git@github.com:lextudio/ngit.git`, `ssh://` and `sftp://`. A program that the environment variable `GIT_SSH` names still goes first.
The behaviour and the configuration are those of JGit, so its documentation applies: `~/.ssh/config`, `known_hosts`, key files with and without passphrase, certificates,
jump hosts (`ProxyJump`), passwords and the questions of a server. Questions go to the `CredentialsProvider` of the command.

## Signed commits and tags

As JGit finds nothing by itself here, say once that signatures with SSH keys are made and checked by this package:

```csharp
using NGit.Signing.Ssh;

Signers.Set(GpgConfig.GpgFormat.SSH, new SshSignerFactory().Create());
SignatureVerifiers.Set(GpgConfig.GpgFormat.SSH, new SshSignatureVerifierFactory().Create());
```

After that the settings of git say the rest: `gpg.format = ssh`, `user.signingKey` (the file of a key, or `key::ssh-ed25519 ...` for one in the agent) or
`gpg.ssh.defaultKeyCommand`, and for checking `gpg.ssh.allowedSignersFile` and `gpg.ssh.revocationFile`. Certificates work, too.

## What differs from JGit

- **Agent:** the one of OpenSSH, over `SSH_AUTH_SOCK` or `IdentityAgent`, on Windows over its pipe. Pageant is not supported.
- **Not there:** GSSAPI (also for proxies) and PKCS#11.

## What differs from OpenSSH

This is how JGit and MINA SSHD behave:

- An entry of `known_hosts` without a port counts for port 22 only, also `*`. For another port write `[host]:port`, also with `@revoked`.
- If `known_hosts` does not exist, there is a second question whether to create it.
- `ProxyCommand` is not supported.

Licensed like NGit: the Eclipse Distribution License 1.0 (BSD-3-Clause). SshdSharp is under the Apache License 2.0.
