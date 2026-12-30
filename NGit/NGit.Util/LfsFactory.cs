/*
 * Copyright (C) 2018, Markus Duft <markus.duft@ssi-schaefer.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using Attribute = NGit.Attributes.Attribute;
using Attributes = NGit.Attributes.Attributes;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using JGitText = NGit.Internal.JGitText;
using ObjectLoader = NGit.ObjectLoader;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using PrePushHook = NGit.Hooks.PrePushHook;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * Represents an optionally present LFS support implementation
 *
 * @since 4.11
 */
public class LfsFactory {
	private static LfsFactory instance = new LfsFactory();

	/*
	 * Constructor
	 */
	protected internal LfsFactory() {
	}

	/*
	 * Get the LFS factory instance
	 *
	 * @return the current LFS implementation
	 */
	public static LfsFactory GetInstance() {
		return instance;
	}

	/*
	 * Set the LFS factory instance
	 *
	 * @param instance
	 *            register a {@link LfsFactory} instance as the
	 *            {@link LfsFactory} implementation to use.
	 */
	public static void SetInstance(LfsFactory instance) {
		LfsFactory.instance = instance;
	}

	/*
	 * Whether LFS support is available
	 *
	 * @return whether LFS support is available
	 */
	public virtual bool IsAvailable() {
		return false;
	}

	/*
	 * Apply clean filtering to the given stream, writing the file content to
	 * the LFS storage if required and returning a stream to the LFS pointer
	 * instead.
	 *
	 * @param db
	 *            the repository
	 * @param input
	 *            the original input
	 * @param length
	 *            the expected input stream length
	 * @param attribute
	 *            the attribute used to check for LFS enablement (i.e. "merge",
	 *            "diff", "filter" from .gitattributes).
	 * @return a stream to the content that should be written to the object
	 *         store along with the expected length of the stream. the original
	 *         stream is not applicable.
	 * @throws IOException
	 *             in case of an error
	 */
	public virtual LfsFactory.LfsInputStream ApplyCleanFilter(Repository db, InputStream input, long length, Attribute attribute) {
		return new LfsFactory.LfsInputStream(input, length);
	}

	/*
	 * Apply smudge filtering to a given loader, potentially redirecting it to a
	 * LFS blob which is downloaded on demand.
	 *
	 * @param db
	 *            the repository
	 * @param loader
	 *            the loader for the blob
	 * @param attribute
	 *            the attribute used to check for LFS enablement (i.e. "merge",
	 *            "diff", "filter" from .gitattributes).
	 * @return a loader for the actual data of a blob, or the original loader in
	 *         case LFS is not applicable.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual ObjectLoader ApplySmudgeFilter(Repository db, ObjectLoader loader, Attribute attribute) {
		return loader;
	}

	/*
	 * Retrieve a pre-push hook to be applied using the default error stream.
	 *
	 * @param repo
	 *            the {@link Repository} the hook is applied to.
	 * @param outputStream
	 *            output stream
	 * @return a {@link PrePushHook} implementation or <code>null</code>
	 */
	public virtual PrePushHook GetPrePushHook(Repository repo, PrintStream outputStream) {
		return null;
	}

	/*
	 * Retrieve a pre-push hook to be applied.
	 *
	 * @param repo
	 *            the {@link Repository} the hook is applied to.
	 * @param outputStream
	 *            output stream
	 * @param errorStream
	 *            error stream
	 * @return a {@link PrePushHook} implementation or <code>null</code>
	 * @since 5.6
	 */
	public virtual PrePushHook GetPrePushHook(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return GetPrePushHook(repo, outputStream);
	}

	/*
	 * Retrieve an {@link LfsInstallCommand} which can be used to enable LFS
	 * support (if available) either per repository or for the user.
	 *
	 * @return a command to install LFS support.
	 */
	public virtual LfsFactory.LfsInstallCommand GetInstallCommand() {
		return null;
	}

	/*
	 * Whether LFS is enabled
	 *
	 * @param db
	 *            the repository to check
	 * @return whether LFS is enabled for the given repository locally or
	 *         globally.
	 */
	public virtual bool IsEnabled(Repository db) {
		return false;
	}

	/*
	 * Get git attributes for given path
	 *
	 * @param db
	 *            the repository
	 * @param path
	 *            the path to find attributes for
	 * @return the {@link Attributes} for the given path.
	 * @throws IOException
	 *             in case of an error
	 */
	public static Attributes GetAttributesForPath(Repository db, string path) {
		using (TreeWalk walk = new TreeWalk(db))
		{
			walk.AddTree(new FileTreeIterator(db));
			PathFilter f = PathFilter.Create(path);
			walk.SetFilter(f);
			walk.SetRecursive(false);
			Attributes attr = null;
			while (walk.Next()) {
				if (f.IsDone(walk)) {
					attr = walk.GetAttributes();
					break;
				}
				else if (walk.IsSubtree()) {
					walk.EnterSubtree();
				}
			}
			if (attr == null) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().noPathAttributesFound, path));
			}
			return attr;
		}
	}

	/*
	 * Get attributes for given path and commit
	 *
	 * @param db
	 *            the repository
	 * @param path
	 *            the path to find attributes for
	 * @param commit
	 *            the commit to inspect.
	 * @return the {@link Attributes} for the given path.
	 * @throws IOException
	 *             in case of an error
	 */
	public static Attributes GetAttributesForPath(Repository db, string path, RevCommit commit) {
		if (commit == null) {
			return GetAttributesForPath(db, path);
		}
		using (TreeWalk walk = TreeWalk.ForPath(db, path, commit.GetTree()))
		{
			Attributes attr = walk == null ? null : walk.GetAttributes();
			if (attr == null) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().noPathAttributesFound, path));
			}
			return attr;
		}
	}

	/*
	 * Encapsulate a potentially exchanged {@link InputStream} along with the
	 * expected stream content length.
	 */
	public sealed class LfsInputStream : InputStream {
		/*
		 * The actual stream.
		 */
		internal InputStream stream;

		/*
		 * The expected stream content length.
		 */
		internal long length;

		/*
		 * Create a new wrapper around a certain stream
		 *
		 * @param stream
		 *            the stream to wrap. the stream will be closed on
		 *            {@link #close()}.
		 * @param length
		 *            the expected length of the stream
		 */
		public LfsInputStream(InputStream stream, long length) {
			this.stream = stream;
			this.length = length;
		}

		/*
		 * Create a new wrapper around a temporary buffer.
		 *
		 * @param buffer
		 *            the buffer to initialize stream and length from. The
		 *            buffer will be destroyed on {@link #close()}
		 * @throws IOException
		 *             in case of an error opening the stream to the buffer.
		 */
		public LfsInputStream(TemporaryBuffer buffer) {
			this.stream = buffer.OpenInputStreamWithAutoDestroy();
			this.length = buffer.Length();
		}

		public override void Close() {
			stream.Close();
		}

		public override int Read() {
			return stream.Read();
		}

		public override int Read(byte[] b, int off, int len) {
			return stream.Read(b, off, len);
		}

		/*
		 * Get stream length
		 *
		 * @return the length of the stream
		 */
		public long GetLength() {
			return length;
		}
	}

	/*
	 * A command to enable LFS. Optionally set a {@link Repository} to enable
	 * locally on the repository only.
	 */
	public interface LfsInstallCommand : Callable<object> {
		/*
		 * Set the repository to enable LFS for
		 *
		 * @param repo
		 *            the repository to enable support for.
		 * @return The {@link LfsInstallCommand} for chaining.
		 */
		LfsFactory.LfsInstallCommand SetRepository(Repository repo);
	}
}
