# NGit

A managed implementation of git for .NET: [Eclipse JGit](https://github.com/eclipse-jgit/jgit), converted from Java to C#.

This is a fork of [mono/ngit](https://github.com/mono/ngit), which Lluis Sanchez and others made and which is archived; its last JGit is of 2013. The fork keeps the
idea and the layout, and converts today's JGit with a new converter. The API is that of today's JGit, so programs for the old NGit need changes.

| Folder | What it is |
|---|---|
| `NGit/` | JGit in C#, made by `gen/convert.ps1`, one folder for each namespace: the package `LeXtudio.NGit`. [Its README](NGit/README.md) says what is left out |
| `Sharpen/` | the types of the Java library that JGit uses, written for .NET; part of the same assembly |
| `LeXtudio.EmbeddedGit/` | the commands of git, with the options and the output of the real one, for programs that cannot start another program: [README](LeXtudio.EmbeddedGit/README.md) |
| `LeXtudio.EmbeddedGit.Tests/` | runs the same commands with the installed git and compares |
| `gen/` | the converter |

The packages are on lextudio's [GitHub Packages](https://github.com/orgs/lextudio/packages). They are previews. [OpenDevelop](https://github.com/lextudio/OpenDevelop)
is moving the git of its iPad version to them.

## Building

```
dotnet build ngit.slnx -c Release
dotnet test --project LeXtudio.EmbeddedGit.Tests -c Release
```

It needs the .NET 11 SDK, and the tests need git. To publish, change `Version` in both projects and push the tag `v<version of LeXtudio.NGit>`.

## Taking a newer JGit

1. Name its commit in `gen/sources.json` and in `NGit/README.md`.
2. Run `gen/convert.ps1`. It gets JGit and Eclipse's Java parser, applies `gen/jgit.patch`, and writes `NGit/`. It needs a JDK 25.
3. When the patch no longer applies, or `javac` or the C# compiler complains, change `gen/jgit.patch`, the converter in `gen/src` or `Sharpen/`. `NGit/NGit*` is never
   changed by hand.

The converter reads all files with Eclipse's parser, writes newer words of Java as older ones (`Desugar.java`), and translates the result (`Translator.java`). The
sources in `gen/stubs` stand for three libraries that JGit uses; the parser needs their types, and `Sharpen/Libraries.cs` has them in C#.

JGit's own tests, converted in the same way, gave 5992 passed, 17 failed and 43 skipped on macOS on 2026-12-29. The 17 need Git LFS, expect the exact size of what Java's
zlib writes, use the encoding EUC-JP, or test details of Java. These tests are not in this repository yet.

## License

NGit is licensed like JGit, under the Eclipse Distribution License 1.0 (BSD-3-Clause), with one file under MIT: see [LICENSE](LICENSE). `Sharpen/` and `gen/` have the same
license. `LeXtudio.EmbeddedGit` is under the [MIT license](LeXtudio.EmbeddedGit/LICENSE).
