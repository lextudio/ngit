/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using Config = NGit.Config;
using Repository = NGit.Repository;

/// <summary>Configuration used by a reftable writer when constructing the stream.</summary>
public class ReftableConfig {
	private int refBlockSize = 4 << 10;

	private int logBlockSize;

	private int restartInterval;

	private int maxIndexLevels;

	private bool alignBlocks = true;

	private bool indexObjects = true;

	/// <summary>Create a default configuration.</summary>
	public ReftableConfig() {
	}

	/// <summary>Create a configuration honoring the repository's settings.</summary>
	/// <param name="db">
	/// the repository to read settings from. The repository is not
	///            retained by the new configuration, instead its settings are
	///            copied during the constructor.
	/// </param>
	public ReftableConfig(Repository db) {
		FromConfig(db.GetConfig());
	}

	/// <summary>
	/// Create a configuration honoring settings in a
	/// <see cref="Config"/>.
	/// </summary>
	/// <param name="cfg">
	/// the source to read settings from. The source is not retained
	///            by the new configuration, instead its settings are copied
	///            during the constructor.
	/// </param>
	public ReftableConfig(Config cfg) {
		FromConfig(cfg);
	}

	/// <summary>Copy an existing configuration to a new instance.</summary>
	/// <param name="cfg">the source configuration to copy from.</param>
	public ReftableConfig(ReftableConfig cfg) {
		this.refBlockSize = cfg.refBlockSize;
		this.logBlockSize = cfg.logBlockSize;
		this.restartInterval = cfg.restartInterval;
		this.maxIndexLevels = cfg.maxIndexLevels;
		this.alignBlocks = cfg.alignBlocks;
		this.indexObjects = cfg.indexObjects;
	}

	/// <summary>Get desired output block size for references, in bytes.</summary>
	/// <value>desired output block size for references, in bytes.</value>
	public virtual int RefBlockSize {
		get {
			return refBlockSize;
		}
		set {
			if (value > ReftableConstants.MAX_BLOCK_SIZE) {
				throw new System.ArgumentException();
			}
			refBlockSize = JavaMath.Max(0, value);
		}
	}

	/// <summary>Get desired output block size for log entries, in bytes.</summary>
	/// <value>
	/// desired output block size for log entries, in bytes. If 0 the
	///         writer will default to <c>2 * getRefBlockSize()</c>.
	/// </value>
	public virtual int LogBlockSize {
		get {
			return logBlockSize;
		}
		set {
			if (value > ReftableConstants.MAX_BLOCK_SIZE) {
				throw new System.ArgumentException();
			}
			logBlockSize = JavaMath.Max(0, value);
		}
	}

	/// <summary>Get number of references between binary search markers.</summary>
	/// <value>number of references between binary search markers.</value>
	public virtual int RestartInterval {
		get {
			return restartInterval;
		}
		set {
			restartInterval = JavaMath.Max(0, value);
		}
	}

	/// <summary>Get maximum depth of the index; 0 for unlimited.</summary>
	/// <value>maximum depth of the index; 0 for unlimited.</value>
	public virtual int MaxIndexLevels {
		get {
			return maxIndexLevels;
		}
		set {
			maxIndexLevels = JavaMath.Max(0, value);
		}
	}

	/// <summary>Whether the writer should align blocks.</summary>
	/// <value><c>true</c> if the writer should align blocks.</value>
	public virtual bool IsAlignBlocks {
		get {
			return alignBlocks;
		}
		set {
			alignBlocks = value;
		}
	}

	/// <summary>Whether the writer should index object to ref.</summary>
	/// <value><c>true</c> if the writer should index object to ref.</value>
	public virtual bool IsIndexObjects {
		get {
			return indexObjects;
		}
		set {
			indexObjects = value;
		}
	}

	/// <summary>
	/// Update properties by setting fields from the configuration.
	///
	/// If a property's corresponding variable is not defined in the supplied
	/// configuration, then it is left unmodified.
	/// </summary>
	/// <param name="rc">configuration to read properties from.</param>
	public virtual void FromConfig(Config rc) {
		refBlockSize = rc.GetInt("reftable", "blockSize", refBlockSize);
		//$NON-NLS-1$ //$NON-NLS-2$
		logBlockSize = rc.GetInt("reftable", "logBlockSize", logBlockSize);
		//$NON-NLS-1$ //$NON-NLS-2$
		restartInterval = rc.GetInt("reftable", "restartInterval", restartInterval);
		//$NON-NLS-1$ //$NON-NLS-2$
		maxIndexLevels = rc.GetInt("reftable", "indexLevels", maxIndexLevels);
		//$NON-NLS-1$ //$NON-NLS-2$
		alignBlocks = rc.GetBoolean("reftable", "alignBlocks", alignBlocks);
		//$NON-NLS-1$ //$NON-NLS-2$
		indexObjects = rc.GetBoolean("reftable", "indexObjects", indexObjects);
		//$NON-NLS-1$ //$NON-NLS-2$
	}
}
