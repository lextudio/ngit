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
	/// <seealso cref="FileMode.TypeTree"/>
	/// <seealso cref="FileMode.TypeSymlink"/>
	/// <seealso cref="FileMode.TypeFile"/>
	/// <seealso cref="FileMode.TypeGitlink"/>
	/// <seealso cref="FileMode.TypeMissing"/>
	[Sharpen.JavaName("TYPE_MASK")] public const int TypeMask = 61440;

	/// <summary>Bit pattern for <see cref="FileMode.TypeMask"/> matching <see cref="FileMode.Tree"/>.</summary>
	[Sharpen.JavaName("TYPE_TREE")] public const int TypeTree = 16384;

	/// <summary>Bit pattern for <see cref="FileMode.TypeMask"/> matching <see cref="FileMode.Symlink"/>.</summary>
	[Sharpen.JavaName("TYPE_SYMLINK")] public const int TypeSymlink = 40960;

	/// <summary>Bit pattern for <see cref="FileMode.TypeMask"/> matching <see cref="FileMode.RegularFile"/>.</summary>
	[Sharpen.JavaName("TYPE_FILE")] public const int TypeFile = 32768;

	/// <summary>Bit pattern for <see cref="FileMode.TypeMask"/> matching <see cref="FileMode.Gitlink"/>.</summary>
	[Sharpen.JavaName("TYPE_GITLINK")] public const int TypeGitlink = 57344;

	/// <summary>Bit pattern for <see cref="FileMode.TypeMask"/> matching <see cref="FileMode.Missing"/>.</summary>
	[Sharpen.JavaName("TYPE_MISSING")] public const int TypeMissing = 0;

	internal sealed class FileMode_1 : FileMode {
		internal FileMode_1(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TypeMask) == TypeTree;
		}
	}

	/// <summary>Mode indicating an entry is a tree (aka directory).</summary>
	[Sharpen.JavaName("TREE")] public static readonly FileMode Tree = new FileMode_1(TypeTree, Constants.ObjTree);

	internal sealed class FileMode_2 : FileMode {
		internal FileMode_2(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TypeMask) == TypeSymlink;
		}
	}

	/// <summary>Mode indicating an entry is a symbolic link.</summary>
	[Sharpen.JavaName("SYMLINK")] public static readonly FileMode Symlink = new FileMode_2(TypeSymlink, Constants.ObjBlob);

	internal sealed class FileMode_3 : FileMode {
		internal FileMode_3(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TypeMask) == TypeFile && (modeBits & 73) == 0;
		}
	}

	/// <summary>Mode indicating an entry is a non-executable file.</summary>
	[Sharpen.JavaName("REGULAR_FILE")] public static readonly FileMode RegularFile = new FileMode_3(33188, Constants.ObjBlob);

	internal sealed class FileMode_4 : FileMode {
		internal FileMode_4(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TypeMask) == TypeFile && (modeBits & 73) != 0;
		}
	}

	/// <summary>Mode indicating an entry is an executable file.</summary>
	[Sharpen.JavaName("EXECUTABLE_FILE")] public static readonly FileMode ExecutableFile = new FileMode_4(33261, Constants.ObjBlob);

	internal sealed class FileMode_5 : FileMode {
		internal FileMode_5(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return (modeBits & TypeMask) == TypeGitlink;
		}
	}

	/// <summary>Mode indicating an entry is a submodule commit in another repository.</summary>
	[Sharpen.JavaName("GITLINK")] public static readonly FileMode Gitlink = new FileMode_5(TypeGitlink, Constants.ObjCommit);

	internal sealed class FileMode_6 : FileMode {
		internal FileMode_6(int base0_, int base1_) : base(base0_, base1_) {
		}

		public override bool Equals(int modeBits) {
			return modeBits == 0;
		}
	}

	/// <summary>Mode indicating an entry is missing during parallel walks.</summary>
	[Sharpen.JavaName("MISSING")] public static readonly FileMode Missing = new FileMode_6(TypeMissing, Constants.ObjBad);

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
		switch (bits & TypeMask) {
		case TypeMissing:
			if (bits == 0) {
				return Missing;
			}
			break;
		case TypeTree:
			return Tree;
		case TypeFile:
			if ((bits & 73) != 0) {
				return ExecutableFile;
			}
			return RegularFile;
		case TypeSymlink:
			return Symlink;
		case TypeGitlink:
			return Gitlink;
		}
		return new FileMode_7(bits, bits, Constants.ObjBad);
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
