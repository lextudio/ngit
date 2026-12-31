/*
 * Copyright (C) 2019, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Equality = NGit.Util.Equality;
using ObjectId = NGit.ObjectId;

internal class PackFileSnapshot : FileSnapshot {
	[Sharpen.JavaName("MISSING_CHECKSUM")] private static readonly ObjectId MissingChecksum = ObjectId.ZeroId();

	/// <summary>Record a snapshot for a specific packfile path.</summary>
	/// <param name="path">
	/// the path to later remember. The path's current status
	///            information is saved.
	/// </param>
	/// <returns>the snapshot.</returns>
	/// <remarks>This method should be invoked before the packfile is accessed.</remarks>
	public static PackFileSnapshot Save(File path) {
		return new PackFileSnapshot(path);
	}

	private AnyObjectId checksum = MissingChecksum;

	private bool wasChecksumChanged;

	internal PackFileSnapshot(File packFile) : base(packFile) {
	}

	internal virtual void SetChecksum(AnyObjectId checksum) {
		this.checksum = checksum;
	}

	public override bool IsModified(File packFile) {
		if (!base.IsModified(packFile)) {
			return false;
		}
		if (WasSizeChanged() || WasFileKeyChanged() || !WasLastModifiedRacilyClean()) {
			return true;
		}
		return IsChecksumChanged(packFile);
	}

	internal virtual bool IsChecksumChanged(File packFile) {
		return wasChecksumChanged = !Equality.IsSameInstance<AnyObjectId>(checksum, MissingChecksum) && !checksum.Equals(ReadChecksum(packFile));
	}

	private AnyObjectId ReadChecksum(File packFile) {
		try {
			using (RandomAccessFile fd = new RandomAccessFile(packFile, "r"))
			{
				//$NON-NLS-1$
				fd.Seek(fd.Length() - 20);
				byte[] buf = new byte[20];
				fd.ReadFully(buf, 0, 20);
				return ObjectId.FromRaw(buf);
			}
		}
		catch (System.IO.IOException e) {
			return MissingChecksum;
		}
	}

	internal virtual bool WasChecksumChanged() {
		return wasChecksumChanged;
	}

	public override string ToString() {
		return "PackFileSnapshot [checksum=" + checksum + ", " + base.ToString() + "]";
	}
}
