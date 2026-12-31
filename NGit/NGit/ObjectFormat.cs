/*
 * Copyright (C) 2026, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using SHA1 = NGit.Util.Sha1.SHA1;
using Sha1CollisionException = NGit.Util.Sha1.Sha1CollisionException;

/// <summary>The hash algorithms Git uses to name objects.</summary>
/// <remarks>
/// A repository uses one object format, set in its configuration as
/// <c>extensions.objectFormat</c>; a repository without it uses SHA-1. There is
/// deliberately no process-wide default: the format is a property of the
/// repository.
/// </remarks>
public class ObjectFormat : Sharpen.Enum {
	/// <summary>SHA-1 hash format.</summary>
	[Sharpen.JavaName("SHA1")] public static readonly ObjectFormat Sha1 = (ObjectFormat)new ObjectFormat("sha1", "SHA-1", 20, 1, "e69de29bb2d1d6434b8b29ae775ad8c2e48c5391", "4b825dc642cb6eb9a060e54bf8d69288fbee4904").Init("SHA1", 0);

	//$NON-NLS-1$
	/// <summary>SHA-256 hash format.</summary>
	[Sharpen.JavaName("SHA256")] public static readonly ObjectFormat Sha256 = (ObjectFormat)new ObjectFormat("sha256", "SHA-256", 32, 2, "473a0f4c3be8a93681a267e3b1e9a7dcda1185436fe141f7749120a303721813", "6ef19b41225c5369f1c104d45d8d85efa9b057b53b14b4b9b939dd74decc5321").Init("SHA256", 1);

	private static readonly ObjectFormat[] values_ = { Sha1, Sha256 };

	public static ObjectFormat[] Values() {
		return (ObjectFormat[])values_.Clone();
	}

	public static ObjectFormat ValueOf(string name) {
		return (ObjectFormat)Sharpen.Enum.ValueOf(typeof(ObjectFormat), name);
	}

	//$NON-NLS-1$
	private readonly string key;

	private readonly string algorithmName;

	private readonly int numBytes;

	private readonly int algorithmIndex;

	private readonly string emptyBlobId;

	private readonly string emptyTreeId;

	internal ObjectFormat(string key, string algorithmName, int numBytes, int algorithmIndex, string emptyBlobId, string emptyTreeId) {
		this.key = key;
		this.algorithmName = algorithmName;
		this.numBytes = numBytes;
		this.algorithmIndex = algorithmIndex;
		this.emptyBlobId = emptyBlobId;
		this.emptyTreeId = emptyTreeId;
	}

	/// <summary>Get the id of the empty blob in this format.</summary>
	/// <value>the id of the empty blob</value>
	public virtual ObjectId EmptyBlobId => ObjectId.FromString(emptyBlobId);

	/// <summary>Get the id of the empty tree in this format.</summary>
	/// <value>the id of the empty tree</value>
	public virtual ObjectId EmptyTreeId => ObjectId.FromString(emptyTreeId);

	/// <summary>
	/// Get the all-zeros id of this format, which Git uses where there is no
	/// object, such as the old id of a ref that is being created.
	/// </summary>
	/// <returns>the all-zeros id</returns>
	public virtual ObjectId ZeroId() {
		return this == Sha1 ? ObjectId.ZeroId() : ObjectFormat.Sha256ZeroId.Id;
	}

	/// <summary>
	/// Holds the SHA-256 all-zeros id, parsed once on first use so that
	/// <see cref="ObjectFormat.ZeroId"/> does not allocate.
	/// </summary>
	internal sealed class Sha256ZeroId {
		[Sharpen.JavaName("ID")] internal static readonly ObjectId Id = ObjectId.FromString("0".Repeat(Sha256.StringLength));
	}

	/// <summary>Get the name of this format in Git configuration.</summary>
	/// <value>
	/// <c>"sha1"</c> or <c>"sha256"</c>, as in
	///         <c>extensions.objectFormat</c>
	/// </value>
	public virtual string Key => key;

	/// <summary>Get the number of hex digits in an object id of this format.</summary>
	/// <value>40 for SHA-1, 64 for SHA-256</value>
	public virtual int StringLength => numBytes * 2;

	/// <summary>Get the number of bytes in an object id of this format.</summary>
	/// <value>20 for SHA-1, 32 for SHA-256</value>
	public virtual int NumBytes => numBytes;

	/// <summary>
	/// Get the hash function id Git writes in commit-graph, multi-pack-index and
	/// reverse index headers.
	/// </summary>
	/// <value>1 for SHA-1, 2 for SHA-256</value>
	public virtual int AlgorithmIndex => algorithmIndex;

	/// <summary>Create a standard digest for this format's hash algorithm.</summary>
	/// <returns>a new digest</returns>
	/// <remarks>
	/// Use it for checksums, such as pack and index trailers. Compute object
	/// names with <see cref="ObjectFormat.NewObjectDigest"/>, which detects SHA-1 collision
	/// attacks.
	/// </remarks>
	public virtual MessageDigest NewMessageDigest() {
		try {
			return MessageDigest.GetInstance(algorithmName);
		}
		catch (NoSuchAlgorithmException e) {
			throw new LinkageError("JVM does not support " + algorithmName, e);
			//$NON-NLS-1$
		}
	}

	/// <summary>Create a digest for computing object names in this format.</summary>
	/// <returns>a new digest for object names in this format</returns>
	/// <remarks>
	/// For SHA-1 this is JGit's collision-detecting
	/// <see cref="SHA1"/> (SHA-1DC):
	/// <c>MessageDigest.digest()</c> throws
	/// <see cref="Sha1CollisionException"/> if the input
	/// contains a known collision attack. SHA-256 uses the standard digest.
	/// </remarks>
	public virtual MessageDigest NewObjectDigest() {
		if (this == Sha1) {
			return new ObjectFormat.CollisionDetectingSha1();
		}
		return NewMessageDigest();
	}

	/// <summary>
	/// Adapts the collision-detecting <see cref="SHA1"/> to
	/// <c>MessageDigest</c>.
	/// </summary>
	internal sealed class CollisionDetectingSha1 : MessageDigest {
		// Fully qualified: inside this enum, SHA1 names the constant.
		internal readonly SHA1 sha1 = SHA1.NewInstance();

		internal CollisionDetectingSha1() : base("SHA-1") {
			//$NON-NLS-1$
		}

		protected override int EngineGetDigestLength() {
			return Sha1.NumBytes;
		}

		protected override void EngineUpdate(byte input) {
			sha1.Update(input);
		}

		protected override void EngineUpdate(byte[] input, int offset, int len) {
			sha1.Update(input, offset, len);
		}

		protected override byte[] EngineDigest() {
			try {
				return sha1.Digest();
			}
			finally {
				sha1.Reset();
			}
		}

		protected override void EngineReset() {
			sha1.Reset();
		}
	}

	/// <summary>Look up the format whose hex representation has the given length.</summary>
	/// <param name="len">number of hex digits in a complete id</param>
	/// <returns>the format with ids of that length, or <c>null</c> if none</returns>
	public static ObjectFormat ForStringLength(int len) {
		foreach (ObjectFormat f in Values()) {
			if (f.StringLength == len) {
				return f;
			}
		}
		return null;
	}

	/// <summary>Look up a format by its name in Git configuration, ignoring case.</summary>
	/// <param name="name">the name, such as the value of <c>extensions.objectFormat</c></param>
	/// <returns>the format with that name</returns>
	/// <exception cref="System.ArgumentException">if <c>name</c> is not a recognized object format</exception>
	public static ObjectFormat FromKey(string name) {
		foreach (ObjectFormat f in Values()) {
			if (f.key.EqualsIgnoreCase(name)) {
				return f;
			}
		}
		throw new System.ArgumentException(Strings.Format("Unknown object format %s", name));
		//$NON-NLS-1$
	}
}
