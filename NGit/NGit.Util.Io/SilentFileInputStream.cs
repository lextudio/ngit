/*
 * Copyright (C) 2018, David Pursehouse <david.pursehouse@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;

/// <summary>An implementation of FileInputStream that ignores any exceptions on close().</summary>
public class SilentFileInputStream : FileInputStream {
	/// <param name="file">the file</param>
	/// <exception cref="System.IO.FileNotFoundException">the file was not found</exception>
	public SilentFileInputStream(File file) : base(file) {
	}

	public override void Close() {
		try {
			base.Close();
		}
		catch (System.IO.IOException e) {
			// Ignore
		}
	}
}
