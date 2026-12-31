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

/*
 * A pack file (or pack related) File.
 *
 * Example: "pack-0123456789012345678901234567890123456789.idx"
 */
public class PackFile : File {
	private const string PREFIX = "pack-";

	//$NON-NLS-1$
	private const string TMP_GC_PREFIX = ".tmp-";

	//$NON-NLS-1$
	private readonly string @base;

	// PREFIX + id i.e.
	// pack-0123456789012345678901234567890123456789
	private readonly string id;

	// i.e. 0123456789012345678901234567890123456789
	private readonly bool hasOldPrefix;

	private readonly global::NGit.Internal.Storage.Pack.PackExt packExt;

	private static string CreateName(string id, global::NGit.Internal.Storage.Pack.PackExt extension) {
		return PREFIX + id + '.' + extension.Extension;
	}

	/*
	 * Create a PackFile for a pack or related file.
	 *
	 * @param file
	 *            File pointing to the location of the file.
	 */
	public PackFile(File file) : this(file.GetParentFile(), file.GetName()) {
	}

	/*
	 * Create a PackFile for a pack or related file.
	 *
	 * @param directory
	 *            Directory to create the PackFile in.
	 * @param id
	 *            the {@link ObjectId} for this pack
	 * @param ext
	 *            the <code>packExt</code> of the name.
	 */
	public PackFile(File directory, ObjectId id, global::NGit.Internal.Storage.Pack.PackExt ext) : this(directory, id.Name(), ext) {
	}

	/*
	 * Create a PackFile for a pack or related file.
	 *
	 * @param directory
	 *            Directory to create the PackFile in.
	 * @param id
	 *            the <code>id</code> (40 Hex char) section of the pack name.
	 * @param ext
	 *            the <code>packExt</code> of the name.
	 */
	public PackFile(File directory, string id, global::NGit.Internal.Storage.Pack.PackExt ext) : this(directory, CreateName(id, ext)) {
	}

	/*
	 * Create a PackFile for a pack or related file.
	 *
	 * @param directory
	 *            Directory to create the PackFile in.
	 * @param name
	 *            Filename (last path section) of the PackFile
	 */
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
		id = @base.StartsWithOrdinal(PREFIX) ? @base.Substring(PREFIX.Length) : @base;
	}

	/*
	 * Getter for the field <code>id</code>.
	 *
	 * @return the <code>id</code> (40 Hex char) section of the name.
	 */
	public virtual string Id => id;

	/*
	 * Getter for the field <code>packExt</code>.
	 *
	 * @return the <code>packExt</code> of the name.
	 */
	public virtual global::NGit.Internal.Storage.Pack.PackExt PackExt => packExt;

	/*
	 * @return whether the file is a temporary GC file
	 */
	public virtual bool IsTmpGCFile => id.StartsWithOrdinal(TMP_GC_PREFIX);

	/*
	 * Create a new similar PackFile with the given extension instead.
	 *
	 * @param ext
	 *            PackExt the extension to use.
	 * @return a PackFile instance with specified extension
	 */
	public virtual PackFile Create(global::NGit.Internal.Storage.Pack.PackExt ext) {
		return new PackFile(GetParentFile(), GetName(ext));
	}

	/*
	 * Create a new similar PackFile in the given directory.
	 *
	 * @param directory
	 *            Directory to create the new PackFile in.
	 * @return a PackFile in the given directory
	 */
	public virtual PackFile CreateForDirectory(File directory) {
		return new PackFile(directory, GetName(false));
	}

	/*
	 * Create a new similar preserved PackFile in the given directory.
	 *
	 * @param directory
	 *            Directory to create the new PackFile in.
	 * @return a PackFile in the given directory with "old-" prefixing the
	 *         extension
	 */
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
