/*
 * Copyright (C) 2016, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs;

using Sharpen;
using AnyLongObjectId = NGit.Lfs.Lib.AnyLongObjectId;
using AtomicObjectOutputStream = NGit.Lfs.Internal.AtomicObjectOutputStream;
using Constants = NGit.Constants;
using CorruptMediaFile = NGit.Lfs.Errors.CorruptMediaFile;
using FileUtils = NGit.Util.FileUtils;
using FilterCommand = NGit.Attributes.FilterCommand;
using FilterCommandFactoryLambda = NGit.Attributes.FilterCommandFactoryLambda;
using FilterCommandRegistry = NGit.Attributes.FilterCommandRegistry;
using IFilterCommandFactory = NGit.Attributes.IFilterCommandFactory;
using Repository = NGit.Repository;

/// <summary>
/// Built-in LFS clean filter
///
/// When new content is about to be added to the git repository and this filter
/// is configured for that content, then this filter will replace the original
/// content with content of a so-called LFS pointer file. The pointer file
/// content will then be added to the git repository. Additionally this filter
/// writes the original content in a so-called 'media file' to '.git/lfs/objects/
/// &lt;first-two-characters-of-contentid&gt;/&lt;rest-of-contentid&gt;'
/// </summary>
/// <seealso href="https://github.com/github/git-lfs/blob/master/docs/spec.md"/>
public class CleanFilter : FilterCommand {
	/// <summary>
	/// The factory is responsible for creating instances of
	/// <see cref="CleanFilter"/>
	/// </summary>
	[Sharpen.JavaName("FACTORY")] public static readonly IFilterCommandFactory Factory = new FilterCommandFactoryLambda((a0_, a1_, a2_) => new CleanFilter(a0_, a1_, a2_));

	/// <summary>
	/// Registers this filter by calling
	/// <see cref="FilterCommandRegistry.Register"/>
	/// </summary>
	internal static void Register() {
		FilterCommandRegistry.Register(Constants.BuiltinFilterPrefix + global::NGit.Lfs.Lib.Constants.AttrFilterDriverPrefix + Constants.AttrFilterTypeClean, Factory);
	}

	// Used to compute the hash for the original content
	private AtomicObjectOutputStream aOut;

	private Lfs lfsUtil;

	// the size of the original content
	private long size;

	// a temporary file into which the original content is written. When no
	// errors occur this file will be renamed to the mediafile
	private Path tmpFile;

	/// <summary>Constructor for CleanFilter.</summary>
	/// <param name="db">the repository</param>
	/// <param name="in">an <c>java.io.InputStream</c> providing the original content</param>
	/// <param name="out">
	/// the <c>java.io.OutputStream</c> into which the content of the
	///            pointer file should be written. That's the content which will
	///            be added to the git repository
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// when the creation of the temporary file fails or when no
	///             <c>java.io.OutputStream</c> for this file can be created
	/// </exception>
	public CleanFilter(Repository db, InputStream @in, OutputStream @out) : base(@in, @out) {
		lfsUtil = new Lfs(db);
		Files.CreateDirectories(lfsUtil.LfsTmpDir);
		tmpFile = lfsUtil.CreateTmpFile();
		this.aOut = new AtomicObjectOutputStream(tmpFile.ToAbsolutePath());
	}

	public override int Run() {
		try {
			byte[] buf = new byte[8192];
			int length = @in.Read(buf);
			if (length != -1) {
				aOut.Write(buf, 0, length);
				size += length;
				return length;
			}
			aOut.Close();
			AnyLongObjectId loid = aOut.Id;
			aOut = null;
			Path mediaFile = lfsUtil.GetMediaFile(loid);
			if (Files.IsRegularFile(mediaFile)) {
				long fsSize = Files.Size(mediaFile);
				if (fsSize != size) {
					throw new CorruptMediaFile(mediaFile, size, fsSize);
				}
				FileUtils.Delete(tmpFile.ToFile());
			}
			else {
				Path parent = mediaFile.GetParent();
				if (parent != null) {
					FileUtils.Mkdirs(parent.ToFile(), true);
				}
				FileUtils.Rename(tmpFile.ToFile(), mediaFile.ToFile(), StandardCopyOption.ATOMIC_MOVE);
			}
			LfsPointer lfsPointer = new LfsPointer(loid, size);
			lfsPointer.Encode(@out);
			@in.Close();
			@out.Close();
			return -1;
		}
		catch (System.IO.IOException e) {
			if (aOut != null) {
				aOut.Abort();
			}
			@in.Close();
			@out.Close();
			throw e;
		}
	}
}
