/*
 * Copyright (c) 2021 Qualcomm Innovation Center, Inc.
 * and other copyright owners as documented in the project's IP log.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;

/// <summary>
/// A pack file (or pack related) File.
///
/// Example: "pack-0123456789012345678901234567890123456789.idx"
/// </summary>
public class PackFile : File {
	[Sharpen.JavaName("PREFIX")] private const string Prefix = "pack-";

	//$NON-NLS-1$
	[Sharpen.JavaName("TMP_GC_PREFIX")] private const string TmpGcPrefix = ".tmp-";

	//$NON-NLS-1$
	private readonly string @base;

	// PREFIX + id i.e.
	// pack-0123456789012345678901234567890123456789
	private readonly string id;

	// i.e. 0123456789012345678901234567890123456789
	private readonly bool hasOldPrefix;

	private readonly global::NGit.Internal.Storage.Pack.PackExt packExt;

	private static string CreateName(string id, global::NGit.Internal.Storage.Pack.PackExt extension) {
		return Prefix + id + '.' + extension.Extension;
	}

	/// <summary>Create a PackFile for a pack or related file.</summary>
	/// <param name="file">File pointing to the location of the file.</param>
	public PackFile(File file) : this(file.GetParentFile(), file.GetName()) {
	}

	/// <summary>Create a PackFile for a pack or related file.</summary>
	/// <param name="directory">Directory to create the PackFile in.</param>
	/// <param name="id">the <see cref="ObjectId"/> for this pack</param>
	/// <param name="ext">the <c>packExt</c> of the name.</param>
	public PackFile(File directory, ObjectId id, global::NGit.Internal.Storage.Pack.PackExt ext) : this(directory, id.Name(), ext) {
	}

	/// <summary>Create a PackFile for a pack or related file.</summary>
	/// <param name="directory">Directory to create the PackFile in.</param>
	/// <param name="id">the <c>id</c> (40 Hex char) section of the pack name.</param>
	/// <param name="ext">the <c>packExt</c> of the name.</param>
	public PackFile(File directory, string id, global::NGit.Internal.Storage.Pack.PackExt ext) : this(directory, CreateName(id, ext)) {
	}

	/// <summary>Create a PackFile for a pack or related file.</summary>
	/// <param name="directory">Directory to create the PackFile in.</param>
	/// <param name="name">Filename (last path section) of the PackFile</param>
	public PackFile(File directory, string name) : base(directory, name) {
		int dot = name.LastIndexOfOrdinal('.');
		if (dot < 0) {
			@base = name;
			hasOldPrefix = false;
			packExt = null;
		}
		else {
			@base = name.SubstringTo(0, dot);
			string tail = name.Substring(dot + 1);
			// ["old-"] + extension
			packExt = GetPackExt(tail);
			string old = tail.SubstringTo(0, tail.Length - Extension.Length);
			hasOldPrefix = old.Equals(GetExtPrefix(true));
		}
		id = @base.StartsWithOrdinal(Prefix) ? @base.Substring(Prefix.Length) : @base;
	}

	/// <summary>Getter for the field <c>id</c>.</summary>
	/// <value>the <c>id</c> (40 Hex char) section of the name.</value>
	public virtual string Id => id;

	/// <summary>Getter for the field <c>packExt</c>.</summary>
	/// <value>the <c>packExt</c> of the name.</value>
	public virtual global::NGit.Internal.Storage.Pack.PackExt PackExt => packExt;

	/// <summary>Whether the file is a temporary GC file</summary>
	/// <value>whether the file is a temporary GC file</value>
	public virtual bool IsTmpGCFile => id.StartsWithOrdinal(TmpGcPrefix);

	/// <summary>Create a new similar PackFile with the given extension instead.</summary>
	/// <param name="ext">PackExt the extension to use.</param>
	/// <returns>a PackFile instance with specified extension</returns>
	public virtual PackFile Create(global::NGit.Internal.Storage.Pack.PackExt ext) {
		return new PackFile(GetParentFile(), GetName(ext));
	}

	/// <summary>Create a new similar PackFile in the given directory.</summary>
	/// <param name="directory">Directory to create the new PackFile in.</param>
	/// <returns>a PackFile in the given directory</returns>
	public virtual PackFile CreateForDirectory(File directory) {
		return new PackFile(directory, GetName(false));
	}

	/// <summary>Create a new similar preserved PackFile in the given directory.</summary>
	/// <param name="directory">Directory to create the new PackFile in.</param>
	/// <returns>
	/// a PackFile in the given directory with "old-" prefixing the
	///         extension
	/// </returns>
	public virtual PackFile CreatePreservedForDirectory(File directory) {
		return new PackFile(directory, GetName(true));
	}

	private string GetName(global::NGit.Internal.Storage.Pack.PackExt ext) {
		return @base + '.' + GetExtPrefix(hasOldPrefix) + ext.Extension;
	}

	private string GetName(bool isPreserved) {
		return @base + '.' + GetExtPrefix(isPreserved) + Extension;
	}

	private string Extension {
		get {
			return packExt == null ? "" : packExt.Extension;
			//$NON-NLS-1$
		}
	}

	private static string GetExtPrefix(bool isPreserved) {
		return isPreserved ? "old-" : "";
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	private static global::NGit.Internal.Storage.Pack.PackExt GetPackExt(string endsWithExtension) {
		foreach (global::NGit.Internal.Storage.Pack.PackExt ext in global::NGit.Internal.Storage.Pack.PackExt.Values()) {
			if (endsWithExtension.Equals(ext.Extension)) {
				return ext;
			}
			if (endsWithExtension.Equals("old-" + ext.Extension)) {
				//$NON-NLS-1$
				return ext;
			}
		}
		throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().unrecognizedPackExtension, endsWithExtension));
	}
}
