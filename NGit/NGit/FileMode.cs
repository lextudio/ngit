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

/// <summary>Constants describing various file modes recognized by GIT.</summary>
/// <remarks>
/// GIT uses a subset of the available UNIX file permission bits. The
/// <c>FileMode</c> class provides access to constants defining the modes
/// actually used by GIT.
/// </remarks>
public abstract class FileMode {
	/// <summary>Mask to apply to a file mode to obtain its type bits.</summary>
	/// <seealso cref="FileMode.TYPE_TREE"/>
	/// <seealso cref="FileMode.TYPE_SYMLINK"/>
	/// <seealso cref="FileMode.TYPE_FILE"/>
	/// <seealso cref="FileMode.TYPE_GITLINK"/>
	/// <seealso cref="FileMode.TYPE_MISSING"/>
	public const int TYPE_MASK = 61440;

	/// <summary>Bit pattern for <see cref="FileMode.TYPE_MASK"/> matching <see cref="FileMode.TREE"/>.</summary>
	public const int TYPE_TREE = 16384;

	/// <summary>Bit pattern for <see cref="FileMode.TYPE_MASK"/> matching <see cref="FileMode.SYMLINK"/>.</summary>
	public const int TYPE_SYMLINK = 40960;

	/// <summary>
	/// Bit pattern for <see cref="FileMode.TYPE_MASK"/> matching <see cref="FileMode.REGULAR_FILE"/>.
	/// </summary>
	public const int TYPE_FILE = 32768;

	/// <summary>Bit pattern for <see cref="FileMode.TYPE_MASK"/> matching <see cref="FileMode.GITLINK"/>.</summary>
	public const int TYPE_GITLINK = 57344;

	/// <summary>Bit pattern for <see cref="FileMode.TYPE_MASK"/> matching <see cref="FileMode.MISSING"/>.</summary>
	public const int TYPE_MISSING = 0;

	internal sealed class FileMode_1 : FileMode {
		internal FileMode_1(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_TREE;
		}
	}

	/// <summary>Mode indicating an entry is a tree (aka directory).</summary>
	public static readonly FileMode TREE = new FileMode_1(TYPE_TREE, Constants.OBJ_TREE);

	internal sealed class FileMode_2 : FileMode {
		internal FileMode_2(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_SYMLINK;
		}
	}

	/// <summary>Mode indicating an entry is a symbolic link.</summary>
	public static readonly FileMode SYMLINK = new FileMode_2(TYPE_SYMLINK, Constants.OBJ_BLOB);

	internal sealed class FileMode_3 : FileMode {
		internal FileMode_3(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_FILE && (modeBits & 73) == 0;
		}
	}

	/// <summary>Mode indicating an entry is a non-executable file.</summary>
	public static readonly FileMode REGULAR_FILE = new FileMode_3(33188, Constants.OBJ_BLOB);

	internal sealed class FileMode_4 : FileMode {
		internal FileMode_4(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_FILE && (modeBits & 73) != 0;
		}
	}

	/// <summary>Mode indicating an entry is an executable file.</summary>
	public static readonly FileMode EXECUTABLE_FILE = new FileMode_4(33261, Constants.OBJ_BLOB);

	internal sealed class FileMode_5 : FileMode {
		internal FileMode_5(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TYPE_MASK) == TYPE_GITLINK;
		}
	}

	/// <summary>Mode indicating an entry is a submodule commit in another repository.</summary>
	public static readonly FileMode GITLINK = new FileMode_5(TYPE_GITLINK, Constants.OBJ_COMMIT);

	internal sealed class FileMode_6 : FileMode {
		internal FileMode_6(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return modeBits == 0;
		}
	}

	/// <summary>Mode indicating an entry is missing during parallel walks.</summary>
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

	/// <summary>Convert a set of mode bits into a FileMode enumerated value.</summary>
	/// <param name="bits">the mode bits the caller has somehow obtained.</param>
	/// <returns>the FileMode instance that represents the given bits.</returns>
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

	/// <summary>
	/// Test a file mode for equality with this
	/// <see cref="FileMode"/> object.
	/// </summary>
	/// <param name="modeBits">a int.</param>
	/// <returns>true if the mode bits represent the same mode as this object</returns>
	public abstract bool Equals(int modeBits);

	/// <summary>Copy this mode as a sequence of octal US-ASCII bytes.</summary>
	/// <param name="os">stream to copy the mode to.</param>
	/// <exception cref="System.IO.IOException">the stream encountered an error during the copy.</exception>
	/// <remarks>
	/// The mode is copied as a sequence of octal digits using the US-ASCII
	/// character encoding. The sequence does not use a leading '0' prefix to
	/// indicate octal notation. This method is suitable for generation of a mode
	/// string within a GIT tree object.
	/// </remarks>
	public virtual void CopyTo(OutputStream os) {
		os.Write(octalBytes);
	}

	/// <summary>
	/// Copy this mode as a sequence of octal US-ASCII bytes.
	///
	/// The mode is copied as a sequence of octal digits using the US-ASCII
	/// character encoding. The sequence does not use a leading '0' prefix to
	/// indicate octal notation. This method is suitable for generation of a mode
	/// string within a GIT tree object.
	/// </summary>
	/// <param name="buf">buffer to copy the mode to.</param>
	/// <param name="ptr">position within <c>buf</c> for first digit.</param>
	public virtual void CopyTo(byte[] buf, int ptr) {
		JavaSystem.Arraycopy(octalBytes, 0, buf, ptr, octalBytes.Length);
	}

	/// <summary>Copy the number of bytes written by <see cref="FileMode.CopyTo"/>.</summary>
	/// <returns>the number of bytes written by <see cref="FileMode.CopyTo"/>.</returns>
	public virtual int CopyToLength() {
		return octalBytes.Length;
	}

	/// <summary>Get the object type that should appear for this type of mode.</summary>
	/// <value>one of the well known object type constants.</value>
	/// <remarks>See the object type constants in <see cref="Constants"/>.</remarks>
	public virtual int ObjectType => objectType;

	/// <summary>Format this mode as an octal string (for debugging only).</summary>
	public override string ToString() {
		return Integer.ToOctalString(modeBits);
	}

	/// <summary>Get the mode bits as an integer.</summary>
	/// <value>The mode bits as an integer.</value>
	public virtual int Bits => modeBits;
}
