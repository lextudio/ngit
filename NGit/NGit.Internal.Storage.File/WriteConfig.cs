/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Config = NGit.Config;
using CoreConfig = NGit.CoreConfig;

internal class WriteConfig {
	/* Key for {@link Config#get(SectionParser)}. */
	internal static readonly Config.SectionParser<WriteConfig> KEY = new Config.SectionParserLambda<WriteConfig>((a0_) => new WriteConfig(a0_));

	private readonly int compression;

	private readonly bool fsyncObjectFiles;

	private readonly bool fsyncRefFiles;

	private WriteConfig(Config rc) {
		compression = rc.Get<CoreConfig>(CoreConfig.KEY).GetCompression();
		fsyncObjectFiles = rc.GetBoolean("core", "fsyncobjectfiles", false);
		//$NON-NLS-1$ //$NON-NLS-2$
		fsyncRefFiles = rc.GetBoolean("core", "fsyncreffiles", false);
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	internal virtual int GetCompression() {
		return compression;
	}

	internal virtual bool GetFSyncObjectFiles() {
		return fsyncObjectFiles;
	}

	internal virtual bool GetFSyncRefFiles() {
		return fsyncRefFiles;
	}
}
