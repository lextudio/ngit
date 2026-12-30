# LeXtudio.EmbeddedGit

A `git` that runs in the process of its caller, in managed code: for an application that cannot start programs, as on iOS.

It is a layer of commands over `LeXtudio.NGit`, which is Eclipse JGit converted to C#. The commands have the options and the output of the real git:
clone, status, diff, add, commit, pull, push, fetch, merge, rebase, cherry-pick, revert, branch, switch, checkout, restore, reset, rm, log, show, blame, remote, submodule, stash,
tag, config, init, ls-files, ls-tree, cat-file, rev-parse, for-each-ref, diff-tree, ls-remote, apply and clean.
There is no editor: a message is given with the command, or is the one that git has for it, and a rebase makes all commits as they are.
It has no hooks, signatures, credential helpers, Git LFS and SSH.
Every address is taken as one of HTTPS, also one for SSH; only this machine may use plain HTTP.

```csharp
int code = EmbeddedGit.Run("/path/of/a/folder", ["clone", "https://github.com/lextudio/DotUninstall"], new GitHost {
    Write = (text, isError) => Console.Write(text),
    GetCredential = address => new NetworkCredential("x-access-token", token),
}, cancellationToken);
```

A call blocks its thread until the command ends, and commands run one after the other. Requests go through `HttpClient`.

Versions up to 0.3 are another program, built on libgit2 with native libraries, from [lextudio/embedded-git](https://github.com/lextudio/embedded-git).
