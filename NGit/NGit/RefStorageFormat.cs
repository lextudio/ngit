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

/// <summary>Ref storage format of a repository, using git's native names.</summary>
public class RefStorageFormat : Sharpen.Enum, Config.ConfigEnum {
	/// <summary>Files format (<c>files</c>).</summary>
	public static readonly RefStorageFormat FILES = (RefStorageFormat)new RefStorageFormat(ConfigConstants.CONFIG_REF_STORAGE_FILES).Init("FILES", 0);

	/// <summary>Reftable format (<c>reftable</c>).</summary>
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

	/// <summary>Parse a git ref storage format name.</summary>
	/// <param name="name">format name, e.g. <c>files</c> or <c>reftable</c>.</param>
	/// <returns>
	/// the matching format, or <c>null</c> if <c>name</c> is
	///         <c>null</c> or not a known format.
	/// </returns>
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
