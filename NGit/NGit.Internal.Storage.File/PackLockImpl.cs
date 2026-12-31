/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using FileUtils = NGit.Util.FileUtils;
using IPackLock = NGit.Transport.IPackLock;

/// <summary>
/// Keeps track of a <see cref="Pack"/>'s
/// associated <c>.keep</c> file.
/// </summary>
public class PackLockImpl : IPackLock {
	private readonly File keepFile;

	/// <summary>Create a new lock for a pack file.</summary>
	/// <param name="packFile">location of the <c>pack-*.pack</c> file.</param>
	/// <param name="fs">the filesystem abstraction used by the repository.</param>
	public PackLockImpl(File packFile, FS fs) {
		File p = packFile.GetParentFile();
		string n = packFile.GetName();
		keepFile = new File(p, n.SubstringTo(0, n.Length - 5) + ".keep");
		//$NON-NLS-1$
	}

	/// <summary>Create the <c>pack-*.keep</c> file, with the given message.</summary>
	/// <param name="msg">message to store in the file.</param>
	/// <returns>true if the keep file was successfully written; false otherwise.</returns>
	/// <exception cref="System.IO.IOException">the keep file could not be written.</exception>
	public virtual bool Lock(string msg) {
		if (msg == null) {
			return false;
		}
		if (!msg.EndsWithOrdinal("\n")) {
			msg += "\n";
		}
		//$NON-NLS-1$
		LockFile lf = new LockFile(keepFile);
		if (!lf.Lock()) {
			return false;
		}
		lf.Write(Constants.Encode(msg));
		return lf.Commit();
	}

	public virtual void Unlock() {
		FileUtils.Delete(keepFile);
	}
}
