/*
 * Copyright (C) 2016, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using FileMode = NGit.FileMode;

/// <summary>Utility functions for paths inside of a Git repository.</summary>
public sealed class Paths {
	/// <summary>Remove trailing <c>'/'</c> if present.</summary>
	/// <param name="path">input path to potentially remove trailing <c>'/'</c> from.</param>
	/// <returns>
	/// null if <c>path == null</c>; <c>path</c> after removing a
	///         trailing <c>'/'</c>.
	/// </returns>
	public static string StripTrailingSeparator(string path) {
		if (path == null || path.IsEmpty()) {
			return path;
		}
		int i = path.Length;
		if (path[path.Length - 1] != '/') {
			return path;
		}
		do {
			i--;
		} while (path[i - 1] == '/');
		return path.SubstringTo(0, i);
	}

	/// <summary>
	/// Determines whether a git path <c>folder</c> is a prefix of another git
	/// path <c>path</c>, or the same as <c>path</c>. An empty <c>folder</c>
	/// is not not considered a prefix and matches only if <c>path</c>
	/// is also empty.
	/// </summary>
	/// <param name="folder">a git path for a directory, without trailing slash</param>
	/// <param name="path">a git path</param>
	/// <returns>
	/// <c>true</c> if <c>folder</c> is a directory prefix of
	///         <c>path</c>, or is equal to <c>path</c>, <c>false</c>
	///         otherwise
	/// </returns>
	public static bool IsEqualOrPrefix(string folder, string path) {
		if (folder.IsEmpty()) {
			return path.IsEmpty();
		}
		bool isPrefix = path.StartsWithOrdinal(folder);
		if (isPrefix) {
			int length = folder.Length;
			return path.Length == length || path[length] == '/';
		}
		return false;
	}

	/// <summary>Compare two paths according to Git path sort ordering rules.</summary>
	/// <param name="aPath">first path buffer. The range <c>[aPos, aEnd)</c> is used.</param>
	/// <param name="aPos">index into <c>aPath</c> where the first path starts.</param>
	/// <param name="aEnd">1 past last index of <c>aPath</c>.</param>
	/// <param name="aMode">
	/// mode of the first file. Trees are sorted as though
	///            <c>aPath[aEnd] == '/'</c>, even if aEnd does not exist.
	/// </param>
	/// <param name="bPath">second path buffer. The range <c>[bPos, bEnd)</c> is used.</param>
	/// <param name="bPos">index into <c>bPath</c> where the second path starts.</param>
	/// <param name="bEnd">1 past last index of <c>bPath</c>.</param>
	/// <param name="bMode">
	/// mode of the second file. Trees are sorted as though
	///            <c>bPath[bEnd] == '/'</c>, even if bEnd does not exist.
	/// </param>
	/// <returns>
	/// &lt;0 if <c>aPath</c> sorts before <c>bPath</c>; 0 if the paths
	///         are the same; &gt;0 if <c>aPath</c> sorts after <c>bPath</c>.
	/// </returns>
	public static int Compare(byte[] aPath, int aPos, int aEnd, int aMode, byte[] bPath, int bPos, int bEnd, int bMode) {
		int cmp = CoreCompare(aPath, aPos, aEnd, aMode, bPath, bPos, bEnd, bMode);
		if (cmp == 0) {
			cmp = LastPathChar(aMode) - LastPathChar(bMode);
		}
		return cmp;
	}

	/// <summary>Compare two paths, checking for identical name.</summary>
	/// <param name="aPath">first path buffer. The range <c>[aPos, aEnd)</c> is used.</param>
	/// <param name="aPos">index into <c>aPath</c> where the first path starts.</param>
	/// <param name="aEnd">1 past last index of <c>aPath</c>.</param>
	/// <param name="bPath">second path buffer. The range <c>[bPos, bEnd)</c> is used.</param>
	/// <param name="bPos">index into <c>bPath</c> where the second path starts.</param>
	/// <param name="bEnd">1 past last index of <c>bPath</c>.</param>
	/// <param name="bMode">
	/// mode of the second file. Trees are sorted as though
	///            <c>bPath[bEnd] == '/'</c>, even if bEnd does not exist.
	/// </param>
	/// <returns>
	/// &lt;0 if no duplicate name could exist;
	///         0 if the paths have the same name;
	///         &gt;0 other <c>bPath</c> should still be checked by caller.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Unlike <c>compare</c> this method returns <c>0</c> when the paths have
	/// the same characters in their names, even if the mode differs. It is
	/// intended for use in validation routines detecting duplicate entries.
	/// </para><para>
	/// Returns <c>0</c> if the names are identical and a conflict exists
	/// between <c>aPath</c> and <c>bPath</c>, as they share the same name.
	/// </para><para>
	/// Returns <c>&lt;0</c> if all possibles occurrences of <c>aPath</c> sort
	/// before <c>bPath</c> and no conflict can happen. In a properly sorted
	/// tree there are no other occurrences of <c>aPath</c> and therefore there
	/// are no duplicate names.
	/// </para><para>
	/// Returns <c>&gt;0</c> when it is possible for a duplicate occurrence of
	/// <c>aPath</c> to appear later, after <c>bPath</c>. Callers should
	/// continue to examine candidates for <c>bPath</c> until the method returns
	/// one of the other return values.</para>
	/// </remarks>
	public static int CompareSameName(byte[] aPath, int aPos, int aEnd, byte[] bPath, int bPos, int bEnd, int bMode) {
		return CoreCompare(aPath, aPos, aEnd, FileMode.TYPE_TREE, bPath, bPos, bEnd, bMode);
	}

	private static int CoreCompare(byte[] aPath, int aPos, int aEnd, int aMode, byte[] bPath, int bPos, int bEnd, int bMode) {
		while (aPos < aEnd && bPos < bEnd) {
			int cmp = (aPath[aPos++] & 0xff) - (bPath[bPos++] & 0xff);
			if (cmp != 0) {
				return cmp;
			}
		}
		if (aPos < aEnd) {
			return (aPath[aPos] & 0xff) - LastPathChar(bMode);
		}
		if (bPos < bEnd) {
			return LastPathChar(aMode) - (bPath[bPos] & 0xff);
		}
		return 0;
	}

	private static int LastPathChar(int mode) {
		if ((mode & FileMode.TYPE_MASK) == FileMode.TYPE_TREE) {
			return '/';
		}
		return 0;
	}

	private Paths() {
	}
}
