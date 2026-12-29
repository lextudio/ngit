# LeXtudio.NGit

A managed implementation of git for .NET, without native code. It is [Eclipse JGit](https://github.com/eclipse-jgit/jgit), converted from Java to C# by a program,
so that it can follow JGit.

- The namespaces are `NGit` for `org.eclipse.jgit` and `Sharpen` for what JGit uses of the Java library. Names of members start with a capital letter;
  otherwise the API is that of JGit: `getHead()` is `GetHead()`.
- Converted from JGit cb6e8e80e5b31e27c3143ef8917082944ff064e8 (8.1.0-SNAPSHOT).
- Left out: the DFS and in-memory storage, the launch of external diff and merge tools, `gitrepo`, `revplot`, `fsck`, Amazon S3, the monitoring through JMX,
  the daemon, Git LFS, and SSH other than through the `ssh` program.
- Licensed like JGit: the Eclipse Distribution License 1.0 (BSD-3-Clause), and MIT for the check against SHA-1 collisions. See LICENSE.
