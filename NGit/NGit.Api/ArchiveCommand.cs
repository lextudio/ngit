/*
 * Copyright (C) 2012 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using Constants = NGit.Constants;
using FileMode = NGit.FileMode;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Create an archive of files from a named tree.</summary>
/// <seealso href="http://git-htmldocs.googlecode.com/git/git-archive.html"/>
/// <remarks>
/// <para>
/// Examples (<c>git</c> is a <see cref="Git"/> instance):
/// </para><para>
/// Create a tarball from HEAD:
///
/// <code>
/// ArchiveCommand.registerFormat("tar", new TarFormat());
/// try {
/// 	git.archive().setTree(db.resolve(&quot;HEAD&quot;)).setOutputStream(out).call();
/// } finally {
/// 	ArchiveCommand.unregisterFormat("tar");
/// }
/// </code>
/// </para><para>
/// Create a ZIP file from master:
///
/// <code>
/// ArchiveCommand.registerFormat("zip", new ZipFormat());
/// try {
/// 	git.archive().
/// 		.setTree(db.resolve(&quot;master&quot;))
/// 		.setFormat("zip")
/// 		.setOutputStream(out)
/// 		.call();
/// } finally {
/// 	ArchiveCommand.unregisterFormat("zip");
/// }
/// </code></para>
/// </remarks>
public class ArchiveCommand : GitCommand<OutputStream> {
	/// <summary>
	/// Archival format.
	///
	/// Usage:
	/// 	Repository repo = git.getRepository();
	/// 	T out = format.createArchiveOutputStream(System.out);
	/// 	try {
	/// 		for (...) {
	/// 			format.putEntry(out, path, mode, repo.open(objectId));
	/// 		}
	/// 		out.close();
	/// 	}
	/// </summary>
	[Sharpen.JavaName("Format")]
	public interface IFormat {
		/// <summary>
		/// Start a new archive. Entries can be included in the archive using the
		/// putEntry method, and then the archive should be closed using its
		/// close method.
		/// </summary>
		/// <param name="s">underlying output stream to which to write the archive.</param>
		/// <returns>new archive object for use in putEntry</returns>
		/// <exception cref="System.IO.IOException">thrown by the underlying output stream for I/O errors</exception>
		Closeable CreateArchiveOutputStream(OutputStream s);

		/// <summary>
		/// Start a new archive. Entries can be included in the archive using the
		/// putEntry method, and then the archive should be closed using its
		/// close method. In addition options can be applied to the underlying
		/// stream. E.g. compression level.
		/// </summary>
		/// <param name="s">underlying output stream to which to write the archive.</param>
		/// <param name="o">
		/// options to apply to the underlying output stream. Keys are
		///            option names and values are option values.
		/// </param>
		/// <returns>new archive object for use in putEntry</returns>
		/// <exception cref="System.IO.IOException">thrown by the underlying output stream for I/O errors</exception>
		Closeable CreateArchiveOutputStream(OutputStream s, Map<string, object> o);

		/// <summary>Write an entry to an archive.</summary>
		/// <param name="out">archive object from createArchiveOutputStream</param>
		/// <param name="tree">the tag, commit, or tree object to produce an archive for</param>
		/// <param name="path">
		/// full filename relative to the root of the archive (with
		///            trailing '/' for directories)
		/// </param>
		/// <param name="mode">
		/// mode (for example FileMode.REGULAR_FILE or
		///            FileMode.SYMLINK)
		/// </param>
		/// <param name="loader">
		/// blob object with data for this entry (null for
		///            directories)
		/// </param>
		/// <exception cref="System.IO.IOException">thrown by the underlying output stream for I/O errors</exception>
		void PutEntry(Closeable @out, ObjectId tree, string path, FileMode mode, ObjectLoader loader);

		/// <summary>
		/// Filename suffixes representing this format (e.g.,
		/// { ".tar.gz", ".tgz" }).
		///
		/// The behavior is undefined when suffixes overlap (if
		/// one format claims suffix ".7z", no other format should
		/// take ".tar.7z").
		/// </summary>
		/// <returns>this format's suffixes</returns>
		Iterable<string> Suffixes();
	}

	/// <summary>
	/// Signals an attempt to use an archival format that ArchiveCommand
	/// doesn't know about (for example due to a typo).
	/// </summary>
	public class UnsupportedFormatException : GitAPIException {
		internal readonly string format;

		/// <param name="format">the problematic format name</param>
		public UnsupportedFormatException(string format) : base(MessageFormat.Format(JGitText.Get().unsupportedArchiveFormat, format)) {
			this.format = format;
		}

		/// <summary>Get the problematic format name</summary>
		/// <value>the problematic format name</value>
		public virtual string Format => format;
	}

	internal class FormatEntry {
		internal readonly ArchiveCommand.IFormat format;

		/// <summary>Number of times this format has been registered.</summary>
		internal readonly int refcnt;

		public FormatEntry(ArchiveCommand.IFormat format, int refcnt) {
			if (format == null) {
				throw new System.NullReferenceException();
			}
			this.format = format;
			this.refcnt = refcnt;
		}
	}

	/// <summary>
	/// Available archival formats (corresponding to values for
	/// the --format= option)
	/// </summary>
	private static readonly Map<string, ArchiveCommand.FormatEntry> formats = new ConcurrentHashMap<string, ArchiveCommand.FormatEntry>();

	/// <summary>
	/// Replaces the entry for a key only if currently mapped to a given
	/// value.
	/// </summary>
	/// <param name="map">a map</param>
	/// <param name="key">key with which the specified value is associated</param>
	/// <param name="oldValue">expected value for the key (null if should be absent).</param>
	/// <param name="newValue">value to be associated with the key (null to remove).</param>
	/// <returns>true if the value was replaced</returns>
	private static bool Replace<K, V>(Map<K, V> map, K key, V oldValue, V newValue) {
		if (oldValue == null && newValue == null) {
			return true;
		}
		if (oldValue == null) {
			return map.PutIfAbsent(key, newValue) == null;
		}
		else if (newValue == null) {
			return map.Remove(key, oldValue);
		}
		else {
			return map.Replace(key, oldValue, newValue);
		}
	}

	/// <summary>
	/// Adds support for an additional archival format.  To avoid
	/// unnecessary dependencies, ArchiveCommand does not have support
	/// for any formats built in; use this function to add them.
	/// </summary>
	/// <param name="name">name of a format (e.g., "tar" or "zip").</param>
	/// <param name="fmt">archiver for that format</param>
	/// <exception cref="JGitInternalException">
	/// A different archival format with that name was
	///              already registered.
	/// </exception>
	/// <remarks>
	/// <para>
	/// OSGi plugins providing formats should call this function at
	/// bundle activation time.
	/// </para><para>
	/// It is okay to register the same archive format with the same
	/// name multiple times, but don't forget to unregister it that
	/// same number of times, too.
	/// </para><para>
	/// Registering multiple formats with different names and the
	/// same or overlapping suffixes results in undefined behavior.
	/// TODO: check that suffixes don't overlap.</para>
	/// </remarks>
	public static void RegisterFormat(string name, ArchiveCommand.IFormat fmt) {
		if (fmt == null) {
			throw new System.NullReferenceException();
		}
		ArchiveCommand.FormatEntry old;
		ArchiveCommand.FormatEntry entry;
		do {
			old = formats.Get(name);
			if (old == null) {
				entry = new ArchiveCommand.FormatEntry(fmt, 1);
				continue;
			}
			if (!old.format.Equals(fmt)) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().archiveFormatAlreadyRegistered, name));
			}
			entry = new ArchiveCommand.FormatEntry(old.format, old.refcnt + 1);
		} while (!Replace<string, ArchiveCommand.FormatEntry>(formats, name, old, entry));
	}

	/// <summary>
	/// Marks support for an archival format as no longer needed so its
	/// Format can be garbage collected if no one else is using it either.
	/// </summary>
	/// <param name="name">name of format (e.g., "tar" or "zip").</param>
	/// <exception cref="JGitInternalException">No such archival format was registered.</exception>
	/// <remarks>
	/// In other words, this decrements the reference count for an
	/// archival format.  If the reference count becomes zero, removes
	/// support for that format.
	/// </remarks>
	public static void UnregisterFormat(string name) {
		ArchiveCommand.FormatEntry old;
		ArchiveCommand.FormatEntry entry;
		do {
			old = formats.Get(name);
			if (old == null) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().archiveFormatAlreadyAbsent, name));
			}
			if (old.refcnt == 1) {
				entry = null;
				continue;
			}
			entry = new ArchiveCommand.FormatEntry(old.format, old.refcnt - 1);
		} while (!Replace<string, ArchiveCommand.FormatEntry>(formats, name, old, entry));
	}

	private static ArchiveCommand.IFormat FormatBySuffix(string filenameSuffix) {
		if (filenameSuffix != null) {
			foreach (ArchiveCommand.FormatEntry entry in formats.Values()) {
				ArchiveCommand.IFormat fmt = entry.format;
				foreach (string sfx in fmt.Suffixes()) {
					if (filenameSuffix.EndsWithOrdinal(sfx)) {
						return fmt;
					}
				}
			}
		}
		return LookupFormat("tar");
		//$NON-NLS-1$
	}

	private static ArchiveCommand.IFormat LookupFormat(string formatName) {
		ArchiveCommand.FormatEntry entry = formats.Get(formatName);
		if (entry == null) {
			throw new ArchiveCommand.UnsupportedFormatException(formatName);
		}
		return entry.format;
	}

	private OutputStream @out;

	private ObjectId tree;

	private string prefix;

	private string format;

	private Map<string, object> formatOptions = new HashMap<string, object>();

	private List<string> paths = new ArrayList<string>();

	/// <summary>Filename suffix, for automatically choosing a format.</summary>
	private string suffix;

	/// <summary>Constructor for ArchiveCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	public ArchiveCommand(global::NGit.Repository repo) : base(repo) {
		SetCallable(false);
	}

	private OutputStream WriteArchive(ArchiveCommand.IFormat fmt) {
		try {
			try {
				using (TreeWalk walk = new TreeWalk(repo))
				using (RevWalk rw = new RevWalk(walk.ObjectReader))
				using (Closeable outa = fmt.CreateArchiveOutputStream(@out, formatOptions))
				{
					string pfx = prefix == null ? "" : prefix;
					//$NON-NLS-1$
					MutableObjectId idBuf = new MutableObjectId();
					ObjectReader reader = walk.ObjectReader;
					RevObject o = rw.Peel(rw.ParseAny(tree));
					walk.Reset(GetTree(o));
					if (!paths.IsEmpty()) {
						walk.Filter = PathFilterGroup.CreateFromStrings(paths);
					}
					// Put base directory into archive
					if (pfx.EndsWithOrdinal("/")) {
						//$NON-NLS-1$
						fmt.PutEntry(outa, o, pfx.ReplaceAll("[/]+$", "/"), FileMode.Tree, null);
					}
					while (walk.Next()) {
						string name = pfx + walk.PathString;
						FileMode mode = walk.GetFileMode(0);
						if (walk.IsSubtree) {
							walk.EnterSubtree();
						}
						if (mode == FileMode.Gitlink) {
							// TODO(jrn): Take a callback to recurse
							// into submodules.
							mode = FileMode.Tree;
						}
						if (mode == FileMode.Tree) {
							fmt.PutEntry(outa, o, name + "/", mode, null);
							//$NON-NLS-1$
							continue;
						}
						walk.GetObjectId(idBuf, 0);
						fmt.PutEntry(outa, o, name, mode, reader.Open(idBuf));
					}
					return @out;
				}
			}
			finally {
				@out.Close();
			}
		}
		catch (System.IO.IOException e) {
			// TODO(jrn): Throw finer-grained errors.
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfArchiveCommand, e);
		}
	}

	public override OutputStream Call() {
		CheckCallable();
		ArchiveCommand.IFormat fmt;
		if (format == null) {
			fmt = FormatBySuffix(suffix);
		}
		else {
			fmt = LookupFormat(format);
		}
		return WriteArchive(fmt);
	}

	/// <summary>Set the tag, commit, or tree object to produce an archive for</summary>
	/// <param name="tree">the tag, commit, or tree object to produce an archive for</param>
	/// <returns>this</returns>
	public virtual ArchiveCommand SetTree(ObjectId tree) {
		if (tree == null) {
			throw new System.ArgumentException();
		}
		this.tree = tree;
		SetCallable(true);
		return this;
	}

	/// <summary>Set string prefixed to filenames in archive</summary>
	/// <param name="prefix">
	/// string prefixed to filenames in archive (e.g., "master/").
	///            null means to not use any leading prefix.
	/// </param>
	/// <returns>this</returns>
	public virtual ArchiveCommand SetPrefix(string prefix) {
		this.prefix = prefix;
		return this;
	}

	/// <summary>
	/// Set the intended filename for the produced archive. Currently the only
	/// effect is to determine the default archive format when none is specified
	/// with <see cref="ArchiveCommand.SetFormat"/>.
	/// </summary>
	/// <param name="filename">intended filename for the archive</param>
	/// <returns>this</returns>
	public virtual ArchiveCommand SetFilename(string filename) {
		int slash = filename.LastIndexOfOrdinal('/');
		int dot = filename.IndexOfOrdinal('.', slash + 1);
		if (dot == -1) {
			this.suffix = "";
		}
		else {
			this.suffix = filename.Substring(dot);
		}
		return this;
	}

	/// <summary>Set output stream</summary>
	/// <param name="out">the stream to which to write the archive</param>
	/// <returns>this</returns>
	public virtual ArchiveCommand SetOutputStream(OutputStream @out) {
		this.@out = @out;
		return this;
	}

	/// <summary>Set archive format</summary>
	/// <param name="fmt">
	/// archive format (e.g., "tar" or "zip"). null means to choose
	///            automatically based on the archive filename.
	/// </param>
	/// <returns>this</returns>
	public virtual ArchiveCommand SetFormat(string fmt) {
		this.format = fmt;
		return this;
	}

	/// <summary>Set archive format options</summary>
	/// <param name="options">archive format options (e.g., level=9 for zip compression).</param>
	/// <returns>this</returns>
	public virtual ArchiveCommand SetFormatOptions(Map<string, object> options) {
		this.formatOptions = options;
		return this;
	}

	/// <summary>
	/// Set an optional parameter path. without an optional path parameter, all
	/// files and subdirectories of the current working directory are included in
	/// the archive. If one or more paths are specified, only these are included.
	/// </summary>
	/// <param name="paths">
	/// file names (e.g <c>file1.c</c>) or directory names (e.g.
	///            <c>dir</c> to add <c>dir/file1</c> and
	///            <c>dir/file2</c>) can also be given to add all files in
	///            the directory, recursively. Fileglobs (e.g. *.c) are not yet
	///            supported.
	/// </param>
	/// <returns>this</returns>
	public virtual ArchiveCommand SetPaths(params string[] paths) {
		this.paths = Arrays.AsList<string>(paths);
		return this;
	}

	private RevTree GetTree(RevObject o) {
		RevTree t;
		if (o is RevCommit) {
			t = ((RevCommit)o).Tree;
		}
		else if (!(o is RevTree)) {
			throw new IncorrectObjectTypeException(tree.ToObjectId(), Constants.TypeTree);
		}
		else {
			t = (RevTree)o;
		}
		return t;
	}
}
