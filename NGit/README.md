# LeXtudio.NGit

A managed implementation of git for .NET, without native code. It is [Eclipse JGit](https://github.com/eclipse-jgit/jgit), converted from Java to C# by a program,
so that it can follow JGit.

- The namespaces are `NGit` for `org.eclipse.jgit` and `Sharpen` for what JGit uses of the Java library. Names of members start with a capital letter;
  otherwise the API is that of JGit: `getHead()` is `GetHead()`.
- Converted from JGit cb6e8e80e5b31e27c3143ef8917082944ff064e8 (8.1.0-SNAPSHOT).
- Git LFS is in `NGit.Lfs`. It works after `BuiltinLFS.Register()`, in repositories with `filter.lfs.useJGitBuiltin` set to `true`. As in JGit, it does not sign in at a
  server over HTTPS.
- Left out: Amazon S3, the monitoring through JMX, and SSH and GPG signatures, which are in the packages `LeXtudio.NGit.Ssh` and `LeXtudio.NGit.Gpg`. Without the first,
  the environment variable `GIT_SSH` can name an `ssh` program. JGit's other modules, such as its HTTP server and its
  command-line program, are not converted.
- Licensed like JGit: the Eclipse Distribution License 1.0 (BSD-3-Clause), and MIT for the check against SHA-1 collisions. See LICENSE.
