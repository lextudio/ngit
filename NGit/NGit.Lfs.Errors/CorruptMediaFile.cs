/*
 * Copyright (C) 2016, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Errors;

using Sharpen;
using LfsText = NGit.Lfs.Internal.LfsText;

/// <summary>Thrown when a LFS mediafile is found which doesn't have the expected size</summary>
public class CorruptMediaFile : System.IO.IOException {
	private Path mediaFile;

	private long expectedSize;

	private long size;

	/// <summary>Constructor for CorruptMediaFile.</summary>
	/// <param name="mediaFile">a <c>java.nio.file.Path</c> object.</param>
	/// <param name="expectedSize">a long.</param>
	/// <param name="size">a long.</param>
	public CorruptMediaFile(Path mediaFile, long expectedSize, long size) : base(MessageFormat.Format(LfsText.Get().inconsistentMediafileLength, mediaFile, expectedSize, size)) {
		this.mediaFile = mediaFile;
		this.expectedSize = expectedSize;
		this.size = size;
	}

	/// <summary>Get the <c>mediaFile</c>.</summary>
	/// <value>the media file which seems to be corrupt</value>
	public virtual Path MediaFile => mediaFile;

	/// <summary>Get the <c>expectedSize</c>.</summary>
	/// <value>the expected size of the media file</value>
	public virtual long ExpectedSize => expectedSize;

	/// <summary>Get the <c>size</c>.</summary>
	/// <value>the actual size of the media file in the file system</value>
	public virtual long Size => size;
}
