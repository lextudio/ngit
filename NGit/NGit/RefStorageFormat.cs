/*
 * Copyright (C) 2026, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/*
 * Ref storage format of a repository, using git's native names.
 *
 * @since 8.0
 */
public class RefStorageFormat : Sharpen.Enum, Config.ConfigEnum {
	/* Files format ({@code files}). */
	public static readonly RefStorageFormat FILES = (RefStorageFormat)new RefStorageFormat(ConfigConstants.CONFIG_REF_STORAGE_FILES).Init("FILES", 0);

	/* Reftable format ({@code reftable}). */
	public static readonly RefStorageFormat REFTABLE = (RefStorageFormat)new RefStorageFormat(ConfigConstants.CONFIG_REF_STORAGE_REFTABLE).Init("REFTABLE", 1);

	private static readonly RefStorageFormat[] values_ = { FILES, REFTABLE };

	public static RefStorageFormat[] Values() {
		return (RefStorageFormat[])values_.Clone();
	}

	public static RefStorageFormat ValueOf(string name) {
		return (RefStorageFormat)Sharpen.Enum.ValueOf(typeof(RefStorageFormat), name);
	}

	private readonly string configValue;

	internal RefStorageFormat(string configValue) {
		this.configValue = configValue;
	}

	public virtual string ToConfigValue() {
		return configValue;
	}

	public virtual bool MatchConfigValue(string @in) {
		return configValue.Equals(@in);
	}

	/*
	 * Parse a git ref storage format name.
	 *
	 * @param name
	 *            format name, e.g. {@code files} or {@code reftable}.
	 * @return the matching format, or {@code null} if {@code name} is
	 *         {@code null} or not a known format.
	 */
	public static RefStorageFormat FromConfigValue(string name) {
		if (name != null) {
			foreach (RefStorageFormat format in Values()) {
				if (format.MatchConfigValue(name)) {
					return format;
				}
			}
		}
		return null;
	}
}
