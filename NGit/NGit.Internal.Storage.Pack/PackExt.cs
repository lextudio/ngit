/*
 * Copyright (C) 2013, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;

/*
 * A pack file extension.
 */
public class PackExt : Sharpen.Enum {
	/* A pack file extension. */
	public static readonly PackExt PACK = (PackExt)new PackExt("pack").Init("PACK", 0);

	//$NON-NLS-1$
	/* A pack index file extension. */
	public static readonly PackExt INDEX = (PackExt)new PackExt("idx").Init("INDEX", 1);

	//$NON-NLS-1$
	/* A keep pack file extension. */
	public static readonly PackExt KEEP = (PackExt)new PackExt("keep").Init("KEEP", 2);

	//$NON-NLS-1$
	/* A pack bitmap index file extension. */
	public static readonly PackExt BITMAP_INDEX = (PackExt)new PackExt("bitmap").Init("BITMAP_INDEX", 3);

	//$NON-NLS-1$
	/* A reftable file. */
	public static readonly PackExt REFTABLE = (PackExt)new PackExt("ref").Init("REFTABLE", 4);

	//$NON-NLS-1$
	/* A pack reverse index file extension. */
	public static readonly PackExt REVERSE_INDEX = (PackExt)new PackExt("rev").Init("REVERSE_INDEX", 5);

	//$NON-NLS-1$
	/* A commit graph file extension. */
	public static readonly PackExt COMMIT_GRAPH = (PackExt)new PackExt("graph").Init("COMMIT_GRAPH", 6);

	//$NON-NLS-1$
	/* An object size index. */
	public static readonly PackExt OBJECT_SIZE_INDEX = (PackExt)new PackExt("objsize").Init("OBJECT_SIZE_INDEX", 7);

	//$NON-NLS-1$
	/* Multi pack index */
	public static readonly PackExt MULTI_PACK_INDEX = (PackExt)new PackExt("midx").Init("MULTI_PACK_INDEX", 8);

	private static readonly PackExt[] values_ = { PACK, INDEX, KEEP, BITMAP_INDEX, REFTABLE, REVERSE_INDEX, COMMIT_GRAPH, OBJECT_SIZE_INDEX, MULTI_PACK_INDEX };

	public static PackExt[] Values() {
		return (PackExt[])values_.Clone();
	}

	public static PackExt ValueOf(string name) {
		return (PackExt)Sharpen.Enum.ValueOf(typeof(PackExt), name);
	}

	//$NON-NLS-1$
	private readonly string ext;

	internal PackExt(string ext) {
		this.ext = ext;
	}

	/*
	 * Get the file extension.
	 *
	 * @return the file extension.
	 */
	public virtual string GetExtension() {
		return ext;
	}

	/*
	 * Get the position of the extension in the enum declaration.
	 *
	 * @return the position of the extension in the enum declaration.
	 */
	public virtual int GetPosition() {
		return Ordinal();
	}

	/*
	 * Get the bit mask of the extension e.g {@code 1 << getPosition()}.
	 *
	 * @return the bit mask of the extension e.g {@code 1 << getPosition()}.
	 */
	public virtual int GetBit() {
		return 1 << GetPosition();
	}

	/*
	 * Format a temporary file extension for this PackExt.
	 *
	 * @return a temporary file extension
	 */
	public virtual string GetTmpExtension() {
		return Strings.Format(".%s_tmp", ext);
		//$NON-NLS-1$
	}

	public override string ToString() {
		return Strings.Format("PackExt[%s, bit=0x%s]", GetExtension(), Integer.ToHexString(GetBit()));
	}
}
