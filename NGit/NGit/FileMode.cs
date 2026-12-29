/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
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
 * Constants describing various file modes recognized by GIT.
 * <p>
 * GIT uses a subset of the available UNIX file permission bits. The
 * <code>FileMode</code> class provides access to constants defining the modes
 * actually used by GIT.
 * </p>
 */
public abstract class FileMode {
	/*
	 * Mask to apply to a file mode to obtain its type bits.
	 *
	 * @see #TYPE_TREE
	 * @see #TYPE_SYMLINK
	 * @see #TYPE_FILE
	 * @see #TYPE_GITLINK
	 * @see #TYPE_MISSING
	 */
	public const int TYPE_MASK = 61440;

	/* Bit pattern for {@link #TYPE_MASK} matching {@link #TREE}. */
	public const int TYPE_TREE = 16384;

	/* Bit pattern for {@link #TYPE_MASK} matching {@link #SYMLINK}. */
	public const int TYPE_SYMLINK = 40960;

	/* Bit pattern for {@link #TYPE_MASK} matching {@link #REGULAR_FILE}. */
	public const int TYPE_FILE = 32768;

	/* Bit pattern for {@link #TYPE_MASK} matching {@link #GITLINK}. */
	public const int TYPE_GITLINK = 57344;

	/* Bit pattern for {@link #TYPE_MASK} matching {@link #MISSING}. */
	public const int TYPE_MISSING = 0;

	internal sealed class FileMode_1 : FileMode {
		internal FileMode_1(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_TREE;
		}
	}

	/*
	 * Mode indicating an entry is a tree (aka directory).
	 */
	public static readonly FileMode TREE = new FileMode_1(TYPE_TREE, Constants.OBJ_TREE);

	internal sealed class FileMode_2 : FileMode {
		internal FileMode_2(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_SYMLINK;
		}
	}

	/* Mode indicating an entry is a symbolic link. */
	public static readonly FileMode SYMLINK = new FileMode_2(TYPE_SYMLINK, Constants.OBJ_BLOB);

	internal sealed class FileMode_3 : FileMode {
		internal FileMode_3(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_FILE && (modeBits & 73) == 0;
		}
	}

	/* Mode indicating an entry is a non-executable file. */
	public static readonly FileMode REGULAR_FILE = new FileMode_3(33188, Constants.OBJ_BLOB);

	internal sealed class FileMode_4 : FileMode {
		internal FileMode_4(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_FILE && (modeBits & 73) != 0;
		}
	}

	/* Mode indicating an entry is an executable file. */
	public static readonly FileMode EXECUTABLE_FILE = new FileMode_4(33261, Constants.OBJ_BLOB);

	internal sealed class FileMode_5 : FileMode {
		internal FileMode_5(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_GITLINK;
		}
	}

	/* Mode indicating an entry is a submodule commit in another repository. */
	public static readonly FileMode GITLINK = new FileMode_5(TYPE_GITLINK, Constants.OBJ_COMMIT);

	internal sealed class FileMode_6 : FileMode {
		internal FileMode_6(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return modeBits == 0;
		}
	}

	/* Mode indicating an entry is missing during parallel walks. */
	public static readonly FileMode MISSING = new FileMode_6(TYPE_MISSING, Constants.OBJ_BAD);

	internal sealed class FileMode_7 : FileMode {
		internal FileMode_7(int val_bits, int base0_, int base1_) : base(base0_, base1_) {
			this.val_bits = val_bits;
		}

		public override bool Equals(int a) {
			return val_bits == a;
		}

		internal readonly int val_bits;
	}

	/*
	 * Convert a set of mode bits into a FileMode enumerated value.
	 *
	 * @param bits
	 *            the mode bits the caller has somehow obtained.
	 * @return the FileMode instance that represents the given bits.
	 */
	public static FileMode FromBits(int bits) {
		switch (bits & TYPE_MASK) {
		case TYPE_MISSING:
			if (bits == 0) {
				return MISSING;
			}
			break;
		case TYPE_TREE:
			return TREE;
		case TYPE_FILE:
			if ((bits & 73) != 0) {
				return EXECUTABLE_FILE;
			}
			return REGULAR_FILE;
		case TYPE_SYMLINK:
			return SYMLINK;
		case TYPE_GITLINK:
			return GITLINK;
		}
		return new FileMode_7(bits, bits, Constants.OBJ_BAD);
	}

	private readonly byte[] octalBytes;

	private readonly int modeBits;

	private readonly int objectType;

	private FileMode(int mode, int expType) {
		modeBits = mode;
		objectType = expType;
		if (mode != 0) {
			byte[] tmp = new byte[10];
			int p = tmp.Length;
			while (mode != 0) {
				tmp[--p] = (byte)('0' + (mode & 7));
				mode >>= 3;
			}
			octalBytes = new byte[tmp.Length - p];
			for (int k = 0; k < octalBytes.Length; k++) {
				octalBytes[k] = tmp[p + k];
			}
		}
		else {
			octalBytes = new byte[] { unchecked((byte)('0')) };
		}
	}

	/*
	 * Test a file mode for equality with this
	 * {@link org.eclipse.jgit.lib.FileMode} object.
	 *
	 * @param modeBits
	 *            a int.
	 * @return true if the mode bits represent the same mode as this object
	 */
	public abstract bool Equals(int modeBits);

	/*
	 * Copy this mode as a sequence of octal US-ASCII bytes.
	 * <p>
	 * The mode is copied as a sequence of octal digits using the US-ASCII
	 * character encoding. The sequence does not use a leading '0' prefix to
	 * indicate octal notation. This method is suitable for generation of a mode
	 * string within a GIT tree object.
	 * </p>
	 *
	 * @param os
	 *            stream to copy the mode to.
	 * @throws java.io.IOException
	 *             the stream encountered an error during the copy.
	 */
	public virtual void CopyTo(OutputStream os) {
		os.Write(octalBytes);
	}

	/*
	 * Copy this mode as a sequence of octal US-ASCII bytes.
	 *
	 * The mode is copied as a sequence of octal digits using the US-ASCII
	 * character encoding. The sequence does not use a leading '0' prefix to
	 * indicate octal notation. This method is suitable for generation of a mode
	 * string within a GIT tree object.
	 *
	 * @param buf
	 *            buffer to copy the mode to.
	 * @param ptr
	 *            position within {@code buf} for first digit.
	 */
	public virtual void CopyTo(byte[] buf, int ptr) {
		JavaSystem.Arraycopy(octalBytes, 0, buf, ptr, octalBytes.Length);
	}

	/*
	 * Copy the number of bytes written by {@link #copyTo(OutputStream)}.
	 *
	 * @return the number of bytes written by {@link #copyTo(OutputStream)}.
	 */
	public virtual int CopyToLength() {
		return octalBytes.Length;
	}

	/*
	 * Get the object type that should appear for this type of mode.
	 * <p>
	 * See the object type constants in {@link org.eclipse.jgit.lib.Constants}.
	 *
	 * @return one of the well known object type constants.
	 */
	public virtual int GetObjectType() {
		return objectType;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Format this mode as an octal string (for debugging only).
	 */
	public override string ToString() {
		return Integer.ToOctalString(modeBits);
	}

	/*
	 * Get the mode bits as an integer.
	 *
	 * @return The mode bits as an integer.
	 */
	public virtual int GetBits() {
		return modeBits;
	}
}
