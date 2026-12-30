# NGit

A managed implementation of git for .NET, without native code. It is [Eclipse JGit](https://github.com/eclipse-jgit/jgit) 8.1.0-SNAPSHOT of December 2026,
converted from Java to C# by a program.

This is a fork of [mono/ngit](https://github.com/mono/ngit) by Lluis Sanchez Gual, Alan McGovern and others, which ended with the JGit of November 2012 and is archived.
The fork has the same idea and layout. The code is new: it was converted from today's JGit by a new converter.

**State:** preview. [OpenDevelop](https://github.com/lextudio/OpenDevelop) tries it for the git of its iPad version.

## Packages

They are on lextudio's [GitHub Packages](https://github.com/orgs/lextudio/packages) and need .NET 11.

| Package | What it is |
|---|---|
| `LeXtudio.NGit` | JGit's API in C#. [Its README](NGit/README.md) says what is left out |
| `LeXtudio.NGit.Ssh` | SSH for it: JGit's own, over [SshdSharp](https://github.com/lextudio/sshd-sharp). [Its README](NGit.Ssh/README.md) says how to use it |
| `LeXtudio.NGit.Gpg` | GPG signatures for it, over Bouncy Castle. [Its README](NGit.Gpg/README.md) says how to use it |
| `LeXtudio.EmbeddedGit` | the commands of git (`clone`, `status`, `commit` ...) with the options and the output of the real one, for a program that cannot start another program. [Its README](LeXtudio.EmbeddedGit/README.md) names them |

```csharp
using NGit.Api;
using NGit.Revwalk;

using Git git = Git.CloneRepository()
    .SetURI("https://github.com/lextudio/ngit.git")
    .SetDirectory(new Sharpen.File("ngit"))
    .Call();
foreach (RevCommit commit in git.Log().SetMaxCount(5).Call())
    Console.WriteLine($"{commit.GetName()[..7]} {commit.GetShortMessage()}");
```

The names are those of JGit with a capital letter, so JGit's documentation applies: `setDirectory` is `SetDirectory`. What JGit takes from the Java library is in the
namespace `Sharpen`, for example `Sharpen.File` for `java.io.File`, and in the package `LeXtudio.Sharpen`.

A program for the old NGit needs changes. The names follow the same rules, but JGit's own API has changed since 2012. SSH, which the old
NGit had built in, is in the package `LeXtudio.NGit.Ssh`.

## Folders

| Folder | What it is |
|---|---|
| `NGit/` | JGit in C#, one folder for each namespace. `gen/convert.ps1` writes it; nobody changes it by hand |
| `NGit.Ssh/` | JGit's SSH module in C#, written by `gen/convert.ps1` like `NGit/`; `own/` is written by hand |
| `NGit.Gpg/` | GPG signatures for NGit, written by hand |
| `LeXtudio.EmbeddedGit/` | the commands of git over NGit |
| `LeXtudio.EmbeddedGit.Tests/` | runs the same commands with the installed git and compares |
| `gen/` | what the conversion of JGit needs beyond the converter: the commit, a patch and stubs |

## Building

```
dotnet build ngit.slnx -c Release
dotnet test --project LeXtudio.EmbeddedGit.Tests -c Release
```

This needs the .NET 11 SDK, and git for the tests. The converter and its support library are in [sharpen](https://github.com/lextudio/sharpen), SSH is over
[sshd-sharp](https://github.com/lextudio/sshd-sharp). With checkouts of the two beside this one they are built with it, and otherwise their
packages are used. Packages of lextudio, among them that of Bouncy Castle, come from GitHub Packages, which needs a token with `read:packages`:

```
dotnet nuget update source lextudio --source https://nuget.pkg.github.com/lextudio/index.json --username <name> --password <token> --store-password-in-clear-text
```

Those for Git LFS, SSH and GPG are skipped where there is no `git-lfs`, `sshd` or `gpg`. CI runs them on Windows and Linux. To publish, change `Version` in the projects that changed, that of `NGit` in any case,
and push the tag `v<version of LeXtudio.NGit>`.

## Taking a newer JGit

1. Name its commit in `gen/sources.json` and in both README files.
2. Run `gen/convert.ps1`. It gets JGit, applies `gen/jgit.patch`, and writes `NGit/` and `NGit.Ssh/`. It needs git, a JDK 25 and the checkouts of sharpen and
   sshd-sharp, where `gen/convert.ps1` of sshd-sharp ran before.
3. When the patch no longer applies, or a compiler complains, change `gen/jgit.patch`, or the converter or the library in sharpen. Its documentation says what
   usually goes wrong.

The files in `gen/stubs` stand for four libraries that JGit uses; the converter needs their types, and the support library and `NGit/own/Json.cs` have them in C#.

JGit's own tests are not in this repository yet. Converted in the same way, they gave 5992 passed, 17 failed and 43 skipped on macOS on 2026-12-29. The 17 need Git LFS,
expect the exact size of what Java's zlib writes, use the encoding EUC-JP, or test details of Java.

## License

NGit has the license of JGit, the Eclipse Distribution License 1.0 (BSD-3-Clause), with one file under MIT: see [LICENSE](LICENSE). The same license applies to
`NGit.Ssh/`, `NGit.Gpg/` and `gen/`. `LeXtudio.EmbeddedGit` is under the [MIT license](LeXtudio.EmbeddedGit/LICENSE).
