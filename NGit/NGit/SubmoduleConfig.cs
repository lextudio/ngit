/*
 * Copyright (C) 2017, David Pursehouse <david.pursehouse@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using StringUtils = NGit.Util.StringUtils;

/// <summary>Submodule section of a Git configuration file.</summary>
public class SubmoduleConfig {
	/// <summary>Config values for submodule.[name].fetchRecurseSubmodules.</summary>
	public class FetchRecurseSubmodulesMode : Sharpen.Enum, Config.ConfigEnum {
		/// <summary>Unconditionally recurse into all populated submodules.</summary>
		public static readonly FetchRecurseSubmodulesMode YES = (FetchRecurseSubmodulesMode)new FetchRecurseSubmodulesMode("true").Init("YES", 0);

		//$NON-NLS-1$
		/// <summary>
		/// Only recurse into a populated submodule when the superproject
		/// retrieves a commit that updates the submodule's reference to a commit
		/// that isn't already in the local submodule clone.
		/// </summary>
		public static readonly FetchRecurseSubmodulesMode ON_DEMAND = (FetchRecurseSubmodulesMode)new FetchRecurseSubmodulesMode("on-demand").Init("ON_DEMAND", 1);

		//$NON-NLS-1$
		/// <summary>Completely disable recursion.</summary>
		public static readonly FetchRecurseSubmodulesMode NO = (FetchRecurseSubmodulesMode)new FetchRecurseSubmodulesMode("false").Init("NO", 2);

		private static readonly FetchRecurseSubmodulesMode[] values_ = { YES, ON_DEMAND, NO };

		public static FetchRecurseSubmodulesMode[] Values() {
			return (FetchRecurseSubmodulesMode[])values_.Clone();
		}

		public static FetchRecurseSubmodulesMode ValueOf(string name) {
			return (FetchRecurseSubmodulesMode)Sharpen.Enum.ValueOf(typeof(FetchRecurseSubmodulesMode), name);
		}

		//$NON-NLS-1$
		internal readonly string configValue;

		internal FetchRecurseSubmodulesMode(string configValue) {
			this.configValue = configValue;
		}

		public virtual string ToConfigValue() {
			return configValue;
		}

		public virtual bool MatchConfigValue(string s) {
			if (StringUtils.IsEmptyOrNull(s)) {
				return false;
			}
			s = s.Replace('-', '_');
			return Name().EqualsIgnoreCase(s) || configValue.EqualsIgnoreCase(s);
		}
	}
}
