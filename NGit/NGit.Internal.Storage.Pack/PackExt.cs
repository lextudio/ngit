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

/// <summary>A pack file extension.</summary>
public class PackExt : Sharpen.Enum {
	/// <summary>A pack file extension.</summary>
	[Sharpen.JavaName("PACK")] public static readonly PackExt Pack = (PackExt)new PackExt("pack").Init("PACK", 0);

	//$NON-NLS-1$
	/// <summary>A pack index file extension.</summary>
	[Sharpen.JavaName("INDEX")] public static readonly PackExt Index = (PackExt)new PackExt("idx").Init("INDEX", 1);

	//$NON-NLS-1$
	/// <summary>A keep pack file extension.</summary>
	[Sharpen.JavaName("KEEP")] public static readonly PackExt Keep = (PackExt)new PackExt("keep").Init("KEEP", 2);

	//$NON-NLS-1$
	/// <summary>A pack bitmap index file extension.</summary>
	[Sharpen.JavaName("BITMAP_INDEX")] public static readonly PackExt BitmapIndex = (PackExt)new PackExt("bitmap").Init("BITMAP_INDEX", 3);

	//$NON-NLS-1$
	/// <summary>A reftable file.</summary>
	[Sharpen.JavaName("REFTABLE")] public static readonly PackExt Reftable = (PackExt)new PackExt("ref").Init("REFTABLE", 4);

	//$NON-NLS-1$
	/// <summary>A pack reverse index file extension.</summary>
	[Sharpen.JavaName("REVERSE_INDEX")] public static readonly PackExt ReverseIndex = (PackExt)new PackExt("rev").Init("REVERSE_INDEX", 5);

	//$NON-NLS-1$
	/// <summary>A commit graph file extension.</summary>
	[Sharpen.JavaName("COMMIT_GRAPH")] public static readonly PackExt CommitGraph = (PackExt)new PackExt("graph").Init("COMMIT_GRAPH", 6);

	//$NON-NLS-1$
	/// <summary>An object size index.</summary>
	[Sharpen.JavaName("OBJECT_SIZE_INDEX")] public static readonly PackExt ObjectSizeIndex = (PackExt)new PackExt("objsize").Init("OBJECT_SIZE_INDEX", 7);

	//$NON-NLS-1$
	/// <summary>Multi pack index</summary>
	[Sharpen.JavaName("MULTI_PACK_INDEX")] public static readonly PackExt MultiPackIndex = (PackExt)new PackExt("midx").Init("MULTI_PACK_INDEX", 8);

	private static readonly PackExt[] values_ = { Pack, Index, Keep, BitmapIndex, Reftable, ReverseIndex, CommitGraph, ObjectSizeIndex, MultiPackIndex };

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

	/// <summary>Get the file extension.</summary>
	/// <value>the file extension.</value>
	public virtual string Extension => ext;

	/// <summary>Get the position of the extension in the enum declaration.</summary>
	/// <value>the position of the extension in the enum declaration.</value>
	public virtual int Position => Ordinal();

	/// <summary>Get the bit mask of the extension e.g <c>1 &lt;&lt; getPosition()</c>.</summary>
	/// <value>the bit mask of the extension e.g <c>1 &lt;&lt; getPosition()</c>.</value>
	public virtual int Bit => 1 << Position;

	/// <summary>Format a temporary file extension for this PackExt.</summary>
	/// <value>a temporary file extension</value>
	public virtual string TmpExtension {
		get {
			return Strings.Format(".%s_tmp", ext);
			//$NON-NLS-1$
		}
	}

	public override string ToString() {
		return Strings.Format("PackExt[%s, bit=0x%s]", Extension, Integer.ToHexString(Bit));
	}
}
