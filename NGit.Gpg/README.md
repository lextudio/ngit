# LeXtudio.NGit.Gpg

GPG signatures for [LeXtudio.NGit](https://github.com/lextudio/ngit), over [Bouncy Castle](https://github.com/lextudio/bc-csharp/tree/generated), in the package `LeXtudio.BouncyCastle.Cryptography`, which is generated from the Java library. It does not need the program `gpg`,
and it is a package of its own so that NGit needs no other library.

```csharp
using NGit.Gpg.Bc;

BouncyCastleGpg.Register();
```

After that NGit signs commits and tags where `commit.gpgSign`, `tag.gpgSign` or the command says so, and `git.VerifySignature()` checks them.

- **Keys** are those of GnuPG, in the folder that `gpg` would use or in the one given to `Register`. The key is `user.signingKey`, or else one with the address of the committer.
- **Without GnuPG** on the device, a folder with two files is enough: `gpg --export > pubring.gpg` and `gpg --export-secret-keys > secring.gpg`.
- **Passphrases** are asked for through the `CredentialsProvider` of the command. The agent of GnuPG is not used.
- **Kinds of keys:** RSA, DSA, ECDSA and Ed25519.

Not supported: keys on a smart card, Ed448, keys in GnuPG's `keyboxd` (the setting `use-keyboxd`; export them as above), `trustdb.gpg`, `gpg.program`, and the signatures of X.509 and SSH.

It follows JGit's module `org.eclipse.jgit.gpg.bc`. Licensed like NGit: the Eclipse Distribution License 1.0 (BSD-3-Clause). Bouncy Castle is under the MIT license.
