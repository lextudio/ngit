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

/// <summary>Represents an optionally present LFS support implementation</summary>
public class LfsFactory {
	private static LfsFactory instance = new LfsFactory();

	/// <summary>Constructor</summary>
	protected internal LfsFactory() {
	}

	/// <summary>Get the LFS factory instance</summary>
	/// <returns>the current LFS implementation</returns>
	public static LfsFactory GetInstance() {
		return instance;
	}

	/// <summary>Set the LFS factory instance</summary>
	/// <param name="instance">
	/// register a <see cref="LfsFactory"/> instance as the
	///            <see cref="LfsFactory"/> implementation to use.
	/// </param>
	public static void SetInstance(LfsFactory instance) {
		LfsFactory.instance = instance;
	}

	/// <summary>Whether LFS support is available</summary>
	/// <value>whether LFS support is available</value>
	public virtual bool IsAvailable => false;

	/// <summary>
	/// Apply clean filtering to the given stream, writing the file content to
	/// the LFS storage if required and returning a stream to the LFS pointer
	/// instead.
	/// </summary>
	/// <param name="db">the repository</param>
	/// <param name="input">the original input</param>
	/// <param name="length">the expected input stream length</param>
	/// <param name="attribute">
	/// the attribute used to check for LFS enablement (i.e. "merge",
	///            "diff", "filter" from .gitattributes).
	/// </param>
	/// <returns>
	/// a stream to the content that should be written to the object
	///         store along with the expected length of the stream. the original
	///         stream is not applicable.
	/// </returns>
	/// <exception cref="System.IO.IOException">in case of an error</exception>
	public virtual LfsFactory.LfsInputStream ApplyCleanFilter(Repository db, InputStream input, long length, Attribute attribute) {
		return new LfsFactory.LfsInputStream(input, length);
	}

	/// <summary>
	/// Apply smudge filtering to a given loader, potentially redirecting it to a
	/// LFS blob which is downloaded on demand.
	/// </summary>
	/// <param name="db">the repository</param>
	/// <param name="loader">the loader for the blob</param>
	/// <param name="attribute">
	/// the attribute used to check for LFS enablement (i.e. "merge",
	///            "diff", "filter" from .gitattributes).
	/// </param>
	/// <returns>
	/// a loader for the actual data of a blob, or the original loader in
	///         case LFS is not applicable.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual ObjectLoader ApplySmudgeFilter(Repository db, ObjectLoader loader, Attribute attribute) {
		return loader;
	}

	/// <summary>Retrieve a pre-push hook to be applied using the default error stream.</summary>
	/// <param name="repo">the <see cref="Repository"/> the hook is applied to.</param>
	/// <param name="outputStream">output stream</param>
	/// <returns>a <see cref="PrePushHook"/> implementation or <c>null</c></returns>
	public virtual PrePushHook GetPrePushHook(Repository repo, PrintStream outputStream) {
		return null;
	}

	/// <summary>Retrieve a pre-push hook to be applied.</summary>
	/// <param name="repo">the <see cref="Repository"/> the hook is applied to.</param>
	/// <param name="outputStream">output stream</param>
	/// <param name="errorStream">error stream</param>
	/// <returns>a <see cref="PrePushHook"/> implementation or <c>null</c></returns>
	public virtual PrePushHook GetPrePushHook(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return GetPrePushHook(repo, outputStream);
	}

	/// <summary>
	/// Retrieve an <see cref="LfsFactory.ILfsInstallCommand"/> which can be used to enable LFS
	/// support (if available) either per repository or for the user.
	/// </summary>
	/// <value>a command to install LFS support.</value>
	public virtual LfsFactory.ILfsInstallCommand InstallCommand => null;

	/// <summary>Whether LFS is enabled</summary>
	/// <param name="db">the repository to check</param>
	/// <returns>
	/// whether LFS is enabled for the given repository locally or
	///         globally.
	/// </returns>
	public virtual bool IsEnabled(Repository db) {
		return false;
	}

	/// <summary>Get git attributes for given path</summary>
	/// <param name="db">the repository</param>
	/// <param name="path">the path to find attributes for</param>
	/// <returns>the <see cref="Attributes"/> for the given path.</returns>
	/// <exception cref="System.IO.IOException">in case of an error</exception>
	public static Attributes GetAttributesForPath(Repository db, string path) {
		using (TreeWalk walk = new TreeWalk(db))
		{
			walk.AddTree(new FileTreeIterator(db));
			PathFilter f = PathFilter.Create(path);
			walk.Filter = f;
			walk.IsRecursive = false;
			Attributes attr = null;
			while (walk.Next()) {
				if (f.IsDone(walk)) {
					attr = walk.Attributes;
					break;
				}
				else if (walk.IsSubtree) {
					walk.EnterSubtree();
				}
			}
			if (attr == null) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().noPathAttributesFound, path));
			}
			return attr;
		}
	}

	/// <summary>Get attributes for given path and commit</summary>
	/// <param name="db">the repository</param>
	/// <param name="path">the path to find attributes for</param>
	/// <param name="commit">the commit to inspect.</param>
	/// <returns>the <see cref="Attributes"/> for the given path.</returns>
	/// <exception cref="System.IO.IOException">in case of an error</exception>
	public static Attributes GetAttributesForPath(Repository db, string path, RevCommit commit) {
		if (commit == null) {
			return GetAttributesForPath(db, path);
		}
		using (TreeWalk walk = TreeWalk.ForPath(db, path, commit.Tree))
		{
			Attributes attr = walk == null ? null : walk.Attributes;
			if (attr == null) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().noPathAttributesFound, path));
			}
			return attr;
		}
	}

	/// <summary>
	/// Encapsulate a potentially exchanged <c>InputStream</c> along with the
	/// expected stream content length.
	/// </summary>
	public sealed class LfsInputStream : InputStream {
		/// <summary>The actual stream.</summary>
		internal InputStream stream;

		/// <summary>The expected stream content length.</summary>
		internal long length;

		/// <summary>Create a new wrapper around a certain stream</summary>
		/// <param name="stream">
		/// the stream to wrap. the stream will be closed on
		///            <c>close()</c>.
		/// </param>
		/// <param name="length">the expected length of the stream</param>
		public LfsInputStream(InputStream stream, long length) {
			this.stream = stream;
			this.length = length;
		}

		/// <summary>Create a new wrapper around a temporary buffer.</summary>
		/// <param name="buffer">
		/// the buffer to initialize stream and length from. The
		///            buffer will be destroyed on <c>close()</c>
		/// </param>
		/// <exception cref="System.IO.IOException">in case of an error opening the stream to the buffer.</exception>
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

		/// <summary>Get stream length</summary>
		/// <value>the length of the stream</value>
		public long Length => length;
	}

	/// <summary>
	/// A command to enable LFS. Optionally set a <see cref="Repository"/> to enable
	/// locally on the repository only.
	/// </summary>
	[Sharpen.JavaName("LfsInstallCommand")]
	public interface ILfsInstallCommand : Callable<object> {
		/// <summary>Set the repository to enable LFS for</summary>
		/// <param name="repo">the repository to enable support for.</param>
		/// <returns>The <see cref="LfsFactory.ILfsInstallCommand"/> for chaining.</returns>
		LfsFactory.ILfsInstallCommand SetRepository(Repository repo);
	}
}
