/*
 * Copyright (C) 2025 Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;

/// <summary>An <c>InputStream</c> that swallows exceptions on <c>close()</c>.</summary>
public class SilentInputStream : FilterInputStream {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SilentInputStream));

	/// <summary>Wraps an existing <c>InputStream</c>.</summary>
	/// <param name="in"><c>InputStream</c> to wrap</param>
	public SilentInputStream(InputStream @in) : base(@in) {
	}

	public override void Close() {
		try {
			base.Close();
		}
		catch (System.IO.IOException e) {
			if (Log.IsDebugEnabled()) {
				Log.Debug("Exception ignored while closing input stream", e);
				//$NON-NLS-1$
			}
		}
	}
}
