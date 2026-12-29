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

/*
 * The hash algorithms Git uses to name objects.
 * <p>
 * A repository uses one object format, set in its configuration as
 * {@code extensions.objectFormat}; a repository without it uses SHA-1. There is
 * deliberately no process-wide default: the format is a property of the
 * repository.
 *
 * @since 8.0
 */
public class ObjectFormat : Sharpen.Enum {
	/* SHA-1 hash format. */
	public static readonly ObjectFormat SHA1 = (ObjectFormat)new ObjectFormat("sha1", "SHA-1", 20, 1, "e69de29bb2d1d6434b8b29ae775ad8c2e48c5391", "4b825dc642cb6eb9a060e54bf8d69288fbee4904").Init("SHA1", 0);

	//$NON-NLS-1$
	/* SHA-256 hash format. */
	public static readonly ObjectFormat SHA256 = (ObjectFormat)new ObjectFormat("sha256", "SHA-256", 32, 2, "473a0f4c3be8a93681a267e3b1e9a7dcda1185436fe141f7749120a303721813", "6ef19b41225c5369f1c104d45d8d85efa9b057b53b14b4b9b939dd74decc5321").Init("SHA256", 1);

	private static readonly ObjectFormat[] values_ = { SHA1, SHA256 };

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

	/*
	 * Get the id of the empty blob in this format.
	 *
	 * @return the id of the empty blob
	 */
	public virtual ObjectId GetEmptyBlobId() {
		return ObjectId.FromString(emptyBlobId);
	}

	/*
	 * Get the id of the empty tree in this format.
	 *
	 * @return the id of the empty tree
	 */
	public virtual ObjectId GetEmptyTreeId() {
		return ObjectId.FromString(emptyTreeId);
	}

	/*
	 * Get the all-zeros id of this format, which Git uses where there is no
	 * object, such as the old id of a ref that is being created.
	 *
	 * @return the all-zeros id
	 */
	public virtual ObjectId ZeroId() {
		return this == SHA1 ? ObjectId.ZeroId() : ObjectFormat.Sha256ZeroId.ID;
	}

	/*
	 * Holds the SHA-256 all-zeros id, parsed once on first use so that
	 * {@link ObjectFormat#zeroId()} does not allocate.
	 */
	internal sealed class Sha256ZeroId {
		internal static readonly ObjectId ID = ObjectId.FromString("0".Repeat(SHA256.GetStringLength()));
	}

	/*
	 * Get the name of this format in Git configuration.
	 *
	 * @return {@code "sha1"} or {@code "sha256"}, as in
	 *         {@code extensions.objectFormat}
	 */
	public virtual string GetKey() {
		return key;
	}

	/*
	 * Get the number of hex digits in an object id of this format.
	 *
	 * @return 40 for SHA-1, 64 for SHA-256
	 */
	public virtual int GetStringLength() {
		return numBytes * 2;
	}

	/*
	 * Get the number of bytes in an object id of this format.
	 *
	 * @return 20 for SHA-1, 32 for SHA-256
	 */
	public virtual int GetNumBytes() {
		return numBytes;
	}

	/*
	 * Get the hash function id Git writes in commit-graph, multi-pack-index and
	 * reverse index headers.
	 *
	 * @return 1 for SHA-1, 2 for SHA-256
	 */
	public virtual int GetAlgorithmIndex() {
		return algorithmIndex;
	}

	/*
	 * Create a standard digest for this format's hash algorithm.
	 * <p>
	 * Use it for checksums, such as pack and index trailers. Compute object
	 * names with {@link #newObjectDigest()}, which detects SHA-1 collision
	 * attacks.
	 *
	 * @return a new digest
	 */
	public virtual MessageDigest NewMessageDigest() {
		try {
			return MessageDigest.GetInstance(algorithmName);
		}
		catch (NoSuchAlgorithmException e) {
			throw new LinkageError("JVM does not support " + algorithmName, e);
			//$NON-NLS-1$
		}
	}

	/*
	 * Create a digest for computing object names in this format.
	 * <p>
	 * For SHA-1 this is JGit's collision-detecting
	 * {@link org.eclipse.jgit.util.sha1.SHA1} (SHA-1DC):
	 * {@link MessageDigest#digest()} throws
	 * {@link org.eclipse.jgit.util.sha1.Sha1CollisionException} if the input
	 * contains a known collision attack. SHA-256 uses the standard digest.
	 *
	 * @return a new digest for object names in this format
	 */
	public virtual MessageDigest NewObjectDigest() {
		if (this == SHA1) {
			return new ObjectFormat.CollisionDetectingSha1();
		}
		return NewMessageDigest();
	}

	/*
	 * Adapts the collision-detecting {@link org.eclipse.jgit.util.sha1.SHA1} to
	 * {@link MessageDigest}.
	 */
	internal sealed class CollisionDetectingSha1 : MessageDigest {
		// Fully qualified: inside this enum, SHA1 names the constant.
		internal readonly global::NGit.Util.Sha1.SHA1 sha1 = global::NGit.Util.Sha1.SHA1.NewInstance();

		internal CollisionDetectingSha1() : base("SHA-1") {
			//$NON-NLS-1$
		}

		protected internal override int EngineGetDigestLength() {
			return SHA1.GetNumBytes();
		}

		protected internal override void EngineUpdate(byte input) {
			sha1.Update(input);
		}

		protected internal override void EngineUpdate(byte[] input, int offset, int len) {
			sha1.Update(input, offset, len);
		}

		protected internal override byte[] EngineDigest() {
			try {
				return sha1.Digest();
			}
			finally {
				sha1.Reset();
			}
		}

		protected internal override void EngineReset() {
			sha1.Reset();
		}
	}

	/*
	 * Look up the format whose hex representation has the given length.
	 *
	 * @param len
	 *            number of hex digits in a complete id
	 * @return the format with ids of that length, or {@code null} if none
	 */
	public static ObjectFormat ForStringLength(int len) {
		foreach (ObjectFormat f in Values()) {
			if (f.GetStringLength() == len) {
				return f;
			}
		}
		return null;
	}

	/*
	 * Look up a format by its name in Git configuration, ignoring case.
	 *
	 * @param name
	 *            the name, such as the value of {@code extensions.objectFormat}
	 * @return the format with that name
	 * @throws IllegalArgumentException
	 *             if {@code name} is not a recognized object format
	 */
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
