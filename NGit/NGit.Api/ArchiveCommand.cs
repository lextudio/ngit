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
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * Create an archive of files from a named tree.
 * <p>
 * Examples (<code>git</code> is a {@link org.eclipse.jgit.api.Git} instance):
 * <p>
 * Create a tarball from HEAD:
 *
 * <pre>
 * ArchiveCommand.registerFormat("tar", new TarFormat());
 * try {
 * 	git.archive().setTree(db.resolve(&quot;HEAD&quot;)).setOutputStream(out).call();
 * } finally {
 * 	ArchiveCommand.unregisterFormat("tar");
 * }
 * </pre>
 * <p>
 * Create a ZIP file from master:
 *
 * <pre>
 * ArchiveCommand.registerFormat("zip", new ZipFormat());
 * try {
 *	git.archive().
 *		.setTree(db.resolve(&quot;master&quot;))
 *		.setFormat("zip")
 *		.setOutputStream(out)
 *		.call();
 * } finally {
 *	ArchiveCommand.unregisterFormat("zip");
 * }
 * </pre>
 *
 * @see <a href="http://git-htmldocs.googlecode.com/git/git-archive.html" >Git
 *      documentation about archive</a>
 * @since 3.1
 */
public class ArchiveCommand : GitCommand<OutputStream> {
	/*
	 * Archival format.
	 *
	 * Usage:
	 *	Repository repo = git.getRepository();
	 *	T out = format.createArchiveOutputStream(System.out);
	 *	try {
	 *		for (...) {
	 *			format.putEntry(out, path, mode, repo.open(objectId));
	 *		}
	 *		out.close();
	 *	}
	 *
	 * @param <T>
	 *            type representing an archive being created.
	 */
	public interface Format {
		/*
		 * Start a new archive. Entries can be included in the archive using the
		 * putEntry method, and then the archive should be closed using its
		 * close method.
		 *
		 * @param s
		 *            underlying output stream to which to write the archive.
		 * @return new archive object for use in putEntry
		 * @throws IOException
		 *             thrown by the underlying output stream for I/O errors
		 */
		Closeable CreateArchiveOutputStream(OutputStream s);

		/*
		 * Start a new archive. Entries can be included in the archive using the
		 * putEntry method, and then the archive should be closed using its
		 * close method. In addition options can be applied to the underlying
		 * stream. E.g. compression level.
		 *
		 * @param s
		 *            underlying output stream to which to write the archive.
		 * @param o
		 *            options to apply to the underlying output stream. Keys are
		 *            option names and values are option values.
		 * @return new archive object for use in putEntry
		 * @throws IOException
		 *             thrown by the underlying output stream for I/O errors
		 * @since 4.0
		 */
		Closeable CreateArchiveOutputStream(OutputStream s, Map<string, object> o);

		/*
		 * Write an entry to an archive.
		 *
		 * @param out
		 *            archive object from createArchiveOutputStream
		 * @param tree
		 *            the tag, commit, or tree object to produce an archive for
		 * @param path
		 *            full filename relative to the root of the archive (with
		 *            trailing '/' for directories)
		 * @param mode
		 *            mode (for example FileMode.REGULAR_FILE or
		 *            FileMode.SYMLINK)
		 * @param loader
		 *            blob object with data for this entry (null for
		 *            directories)
		 * @throws IOException
		 *             thrown by the underlying output stream for I/O errors
		 * @since 4.7
		 */
		void PutEntry(Closeable @out, ObjectId tree, string path, FileMode mode, ObjectLoader loader);

		/*
		 * Filename suffixes representing this format (e.g.,
		 * { ".tar.gz", ".tgz" }).
		 *
		 * The behavior is undefined when suffixes overlap (if
		 * one format claims suffix ".7z", no other format should
		 * take ".tar.7z").
		 *
		 * @return this format's suffixes
		 */
		Iterable<string> Suffixes();
	}

	/*
	 * Signals an attempt to use an archival format that ArchiveCommand
	 * doesn't know about (for example due to a typo).
	 */
	public class UnsupportedFormatException : GitAPIException {
		internal readonly string format;

		/*
		 * @param format the problematic format name
		 */
		public UnsupportedFormatException(string format) : base(MessageFormat.Format(JGitText.Get().unsupportedArchiveFormat, format)) {
			this.format = format;
		}

		/*
		 * Get the problematic format name
		 *
		 * @return the problematic format name
		 */
		public virtual string GetFormat() {
			return format;
		}
	}

	internal class FormatEntry {
		internal readonly ArchiveCommand.Format format;

		/* Number of times this format has been registered. */
		internal readonly int refcnt;

		public FormatEntry(ArchiveCommand.Format format, int refcnt) {
			if (format == null) {
				throw new System.NullReferenceException();
			}
			this.format = format;
			this.refcnt = refcnt;
		}
	}

	/*
	 * Available archival formats (corresponding to values for
	 * the --format= option)
	 */
	private static readonly Map<string, ArchiveCommand.FormatEntry> formats = new ConcurrentHashMap<string, ArchiveCommand.FormatEntry>();

	/*
	 * Replaces the entry for a key only if currently mapped to a given
	 * value.
	 *
	 * @param map a map
	 * @param key key with which the specified value is associated
	 * @param oldValue expected value for the key (null if should be absent).
	 * @param newValue value to be associated with the key (null to remove).
	 * @return true if the value was replaced
	 */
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

	/*
	 * Adds support for an additional archival format.  To avoid
	 * unnecessary dependencies, ArchiveCommand does not have support
	 * for any formats built in; use this function to add them.
	 * <p>
	 * OSGi plugins providing formats should call this function at
	 * bundle activation time.
	 * <p>
	 * It is okay to register the same archive format with the same
	 * name multiple times, but don't forget to unregister it that
	 * same number of times, too.
	 * <p>
	 * Registering multiple formats with different names and the
	 * same or overlapping suffixes results in undefined behavior.
	 * TODO: check that suffixes don't overlap.
	 *
	 * @param name name of a format (e.g., "tar" or "zip").
	 * @param fmt archiver for that format
	 * @throws JGitInternalException
	 *              A different archival format with that name was
	 *              already registered.
	 */
	public static void RegisterFormat(string name, ArchiveCommand.Format fmt) {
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

	/*
	 * Marks support for an archival format as no longer needed so its
	 * Format can be garbage collected if no one else is using it either.
	 * <p>
	 * In other words, this decrements the reference count for an
	 * archival format.  If the reference count becomes zero, removes
	 * support for that format.
	 *
	 * @param name name of format (e.g., "tar" or "zip").
	 * @throws JGitInternalException
	 *              No such archival format was registered.
	 */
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

	private static ArchiveCommand.Format FormatBySuffix(string filenameSuffix) {
		if (filenameSuffix != null) {
			foreach (ArchiveCommand.FormatEntry entry in formats.Values()) {
				ArchiveCommand.Format fmt = entry.format;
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

	private static ArchiveCommand.Format LookupFormat(string formatName) {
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

	/* Filename suffix, for automatically choosing a format. */
	private string suffix;

	/*
	 * Constructor for ArchiveCommand
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	public ArchiveCommand(Repository repo) : base(repo) {
		SetCallable(false);
	}

	private OutputStream WriteArchive(ArchiveCommand.Format fmt) {
		try {
			try {
				using (TreeWalk walk = new TreeWalk(repo))
				using (RevWalk rw = new RevWalk(walk.GetObjectReader()))
				using (Closeable outa = fmt.CreateArchiveOutputStream(@out, formatOptions))
				{
					string pfx = prefix == null ? "" : prefix;
					//$NON-NLS-1$
					MutableObjectId idBuf = new MutableObjectId();
					ObjectReader reader = walk.GetObjectReader();
					RevObject o = rw.Peel(rw.ParseAny(tree));
					walk.Reset(GetTree(o));
					if (!paths.IsEmpty()) {
						walk.SetFilter(PathFilterGroup.CreateFromStrings(paths));
					}
					// Put base directory into archive
					if (pfx.EndsWithOrdinal("/")) {
						//$NON-NLS-1$
						fmt.PutEntry(outa, o, pfx.ReplaceAll("[/]+$", "/"), FileMode.TREE, null);
					}
					while (walk.Next()) {
						string name = pfx + walk.GetPathString();
						FileMode mode = walk.GetFileMode(0);
						if (walk.IsSubtree()) {
							walk.EnterSubtree();
						}
						if (mode == FileMode.GITLINK) {
							// TODO(jrn): Take a callback to recurse
							// into submodules.
							mode = FileMode.TREE;
						}
						if (mode == FileMode.TREE) {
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
		ArchiveCommand.Format fmt;
		if (format == null) {
			fmt = FormatBySuffix(suffix);
		}
		else {
			fmt = LookupFormat(format);
		}
		return WriteArchive(fmt);
	}

	/*
	 * Set the tag, commit, or tree object to produce an archive for
	 *
	 * @param tree
	 *            the tag, commit, or tree object to produce an archive for
	 * @return this
	 */
	public virtual ArchiveCommand SetTree(ObjectId tree) {
		if (tree == null) {
			throw new System.ArgumentException();
		}
		this.tree = tree;
		SetCallable(true);
		return this;
	}

	/*
	 * Set string prefixed to filenames in archive
	 *
	 * @param prefix
	 *            string prefixed to filenames in archive (e.g., "master/").
	 *            null means to not use any leading prefix.
	 * @return this
	 * @since 3.3
	 */
	public virtual ArchiveCommand SetPrefix(string prefix) {
		this.prefix = prefix;
		return this;
	}

	/*
	 * Set the intended filename for the produced archive. Currently the only
	 * effect is to determine the default archive format when none is specified
	 * with {@link #setFormat(String)}.
	 *
	 * @param filename
	 *            intended filename for the archive
	 * @return this
	 */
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

	/*
	 * Set output stream
	 *
	 * @param out
	 *            the stream to which to write the archive
	 * @return this
	 */
	public virtual ArchiveCommand SetOutputStream(OutputStream @out) {
		this.@out = @out;
		return this;
	}

	/*
	 * Set archive format
	 *
	 * @param fmt
	 *            archive format (e.g., "tar" or "zip"). null means to choose
	 *            automatically based on the archive filename.
	 * @return this
	 */
	public virtual ArchiveCommand SetFormat(string fmt) {
		this.format = fmt;
		return this;
	}

	/*
	 * Set archive format options
	 *
	 * @param options
	 *            archive format options (e.g., level=9 for zip compression).
	 * @return this
	 * @since 4.0
	 */
	public virtual ArchiveCommand SetFormatOptions(Map<string, object> options) {
		this.formatOptions = options;
		return this;
	}

	/*
	 * Set an optional parameter path. without an optional path parameter, all
	 * files and subdirectories of the current working directory are included in
	 * the archive. If one or more paths are specified, only these are included.
	 *
	 * @param paths
	 *            file names (e.g <code>file1.c</code>) or directory names (e.g.
	 *            <code>dir</code> to add <code>dir/file1</code> and
	 *            <code>dir/file2</code>) can also be given to add all files in
	 *            the directory, recursively. Fileglobs (e.g. *.c) are not yet
	 *            supported.
	 * @return this
	 * @since 3.4
	 */
	public virtual ArchiveCommand SetPaths(params string[] paths) {
		this.paths = Arrays.AsList<string>(paths);
		return this;
	}

	private RevTree GetTree(RevObject o) {
		RevTree t;
		if (o is RevCommit) {
			t = ((RevCommit)o).GetTree();
		}
		else if (!(o is RevTree)) {
			throw new IncorrectObjectTypeException(tree.ToObjectId(), Constants.TYPE_TREE);
		}
		else {
			t = (RevTree)o;
		}
		return t;
	}
}
