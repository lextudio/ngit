/*
 * Copyright (C) 2026, Matthias Sohn <matthias.sohn@sap.com>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>GC configuration settings.</summary>
public class GcConfig {
	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	public static readonly Config.SectionParser<GcConfig> KEY = new Config.SectionParserLambda<GcConfig>((a0_) => new GcConfig(a0_));

	/// <summary>Whether to pack refs during gc.</summary>
	public class PackRefsMode : Sharpen.Enum {
		/// <summary>Pack no refs.</summary>
		public static readonly PackRefsMode FALSE = (PackRefsMode)new PackRefsMode().Init("FALSE", 0);

		/// <summary>Pack all refs except symbolic refs.</summary>
		public static readonly PackRefsMode TRUE = (PackRefsMode)new PackRefsMode().Init("TRUE", 1);

		/// <summary>Pack all refs except symbolic refs within all non-bare repositories.</summary>
		public static readonly PackRefsMode NOTBARE = (PackRefsMode)new PackRefsMode().Init("NOTBARE", 2);

		private static readonly PackRefsMode[] values_ = { FALSE, TRUE, NOTBARE };

		public static PackRefsMode[] Values() {
			return (PackRefsMode[])values_.Clone();
		}

		public static PackRefsMode ValueOf(string name) {
			return (PackRefsMode)Sharpen.Enum.ValueOf(typeof(PackRefsMode), name);
		}
	}

	private readonly GcConfig.PackRefsMode packRefs;

	/// <summary>Create a new gc configuration from the passed configuration.</summary>
	/// <param name="rc">git configuration</param>
	public GcConfig(Config rc) {
		this.packRefs = rc.GetEnum<GcConfig.PackRefsMode>(ConfigConstants.CONFIG_GC_SECTION, null, ConfigConstants.CONFIG_KEY_PACK_REFS, GcConfig.PackRefsMode.TRUE);
	}

	/// <summary>Create a new gc configuration with the given settings.</summary>
	/// <param name="packRefs">whether to pack refs during gc</param>
	public GcConfig(GcConfig.PackRefsMode packRefs) {
		this.packRefs = packRefs;
	}

	/// <summary>Get the pack refs mode configuring which refs to pack during gc.</summary>
	/// <value>the pack refs mode configuring which refs to pack during gc.</value>
	public virtual GcConfig.PackRefsMode PackRefs => packRefs;
}
