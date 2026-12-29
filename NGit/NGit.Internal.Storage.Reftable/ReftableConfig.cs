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

/*
 * Configuration used by a reftable writer when constructing the stream.
 */
public class ReftableConfig {
	private int refBlockSize = 4 << 10;

	private int logBlockSize;

	private int restartInterval;

	private int maxIndexLevels;

	private bool alignBlocks = true;

	private bool indexObjects = true;

	/*
	 * Create a default configuration.
	 */
	public ReftableConfig() {
	}

	/*
	 * Create a configuration honoring the repository's settings.
	 *
	 * @param db
	 *            the repository to read settings from. The repository is not
	 *            retained by the new configuration, instead its settings are
	 *            copied during the constructor.
	 */
	public ReftableConfig(Repository db) {
		FromConfig(db.GetConfig());
	}

	/*
	 * Create a configuration honoring settings in a
	 * {@link org.eclipse.jgit.lib.Config}.
	 *
	 * @param cfg
	 *            the source to read settings from. The source is not retained
	 *            by the new configuration, instead its settings are copied
	 *            during the constructor.
	 */
	public ReftableConfig(Config cfg) {
		FromConfig(cfg);
	}

	/*
	 * Copy an existing configuration to a new instance.
	 *
	 * @param cfg
	 *            the source configuration to copy from.
	 */
	public ReftableConfig(ReftableConfig cfg) {
		this.refBlockSize = cfg.refBlockSize;
		this.logBlockSize = cfg.logBlockSize;
		this.restartInterval = cfg.restartInterval;
		this.maxIndexLevels = cfg.maxIndexLevels;
		this.alignBlocks = cfg.alignBlocks;
		this.indexObjects = cfg.indexObjects;
	}

	/*
	 * Get desired output block size for references, in bytes.
	 *
	 * @return desired output block size for references, in bytes.
	 */
	public virtual int GetRefBlockSize() {
		return refBlockSize;
	}

	/*
	 * Set desired output block size for references, in bytes.
	 *
	 * @param szBytes
	 *            desired output block size for references, in bytes.
	 */
	public virtual void SetRefBlockSize(int szBytes) {
		if (szBytes > ReftableConstants.MAX_BLOCK_SIZE) {
			throw new System.ArgumentException();
		}
		refBlockSize = JavaMath.Max(0, szBytes);
	}

	/*
	 * Get desired output block size for log entries, in bytes.
	 *
	 * @return desired output block size for log entries, in bytes. If 0 the
	 *         writer will default to {@code 2 * getRefBlockSize()}.
	 */
	public virtual int GetLogBlockSize() {
		return logBlockSize;
	}

	/*
	 * Set desired output block size for log entries, in bytes.
	 *
	 * @param szBytes
	 *            desired output block size for log entries, in bytes. If 0 will
	 *            default to {@code 2 * getRefBlockSize()}.
	 */
	public virtual void SetLogBlockSize(int szBytes) {
		if (szBytes > ReftableConstants.MAX_BLOCK_SIZE) {
			throw new System.ArgumentException();
		}
		logBlockSize = JavaMath.Max(0, szBytes);
	}

	/*
	 * Get number of references between binary search markers.
	 *
	 * @return number of references between binary search markers.
	 */
	public virtual int GetRestartInterval() {
		return restartInterval;
	}

	/*
	 * <p>Setter for the field <code>restartInterval</code>.</p>
	 *
	 * @param interval
	 *            number of references between binary search markers. If
	 *            {@code interval} is 0 (default), the writer will select a
	 *            default value based on the block size.
	 */
	public virtual void SetRestartInterval(int interval) {
		restartInterval = JavaMath.Max(0, interval);
	}

	/*
	 * Get maximum depth of the index; 0 for unlimited.
	 *
	 * @return maximum depth of the index; 0 for unlimited.
	 */
	public virtual int GetMaxIndexLevels() {
		return maxIndexLevels;
	}

	/*
	 * Set maximum number of levels to use in indexes.
	 *
	 * @param levels
	 *            maximum number of levels to use in indexes. Lower levels of
	 *            the index respect {@link #getRefBlockSize()}, and the highest
	 *            level may exceed that if the number of levels is limited.
	 */
	public virtual void SetMaxIndexLevels(int levels) {
		maxIndexLevels = JavaMath.Max(0, levels);
	}

	/*
	 * Whether the writer should align blocks.
	 *
	 * @return {@code true} if the writer should align blocks.
	 */
	public virtual bool IsAlignBlocks() {
		return alignBlocks;
	}

	/*
	 * Whether blocks are written aligned to multiples of
	 * {@link #getRefBlockSize()}.
	 *
	 * @param align
	 *            if {@code true} blocks are written aligned to multiples of
	 *            {@link #getRefBlockSize()}. May increase file size due to NUL
	 *            padding bytes added between blocks. Default is {@code true}.
	 */
	public virtual void SetAlignBlocks(bool align) {
		alignBlocks = align;
	}

	/*
	 * Whether the writer should index object to ref.
	 *
	 * @return {@code true} if the writer should index object to ref.
	 */
	public virtual bool IsIndexObjects() {
		return indexObjects;
	}

	/*
	 * Whether the reftable may include additional storage to efficiently map
	 * from {@code ObjectId} to reference names.
	 *
	 * @param index
	 *            if {@code true} the reftable may include additional storage to
	 *            efficiently map from {@code ObjectId} to reference names. By
	 *            default, {@code true}.
	 */
	public virtual void SetIndexObjects(bool index) {
		indexObjects = index;
	}

	/*
	 * Update properties by setting fields from the configuration.
	 *
	 * If a property's corresponding variable is not defined in the supplied
	 * configuration, then it is left unmodified.
	 *
	 * @param rc
	 *            configuration to read properties from.
	 */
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
