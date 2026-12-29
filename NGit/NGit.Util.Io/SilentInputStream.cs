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

/*
 * An {@link InputStream} that swallows exceptions on {@link #close()}.
 *
 * @since 7.4
 */
public class SilentInputStream : FilterInputStream {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(SilentInputStream));

	/*
	 * Wraps an existing {@link InputStream}.
	 *
	 * @param in
	 *            {@link InputStream} to wrap
	 */
	public SilentInputStream(InputStream @in) : base(@in) {
	}

	public override void Close() {
		try {
			base.Close();
		}
		catch (System.IO.IOException e) {
			if (LOG.IsDebugEnabled()) {
				LOG.Debug("Exception ignored while closing input stream", e);
				//$NON-NLS-1$
			}
		}
	}
}
