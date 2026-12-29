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

/*
 * GC configuration settings.
 *
 * @since 7.6
 */
public class GcConfig {
	/* Key for {@link Config#get(SectionParser)}. */
	public static readonly Config.SectionParser<GcConfig> KEY = new Config.SectionParserLambda<GcConfig>((a0_) => new GcConfig(a0_));

	/*
	 * Whether to pack refs during gc.
	 */
	public class PackRefsMode : Sharpen.Enum {
		/*
		 * Pack no refs.
		 */
		public static readonly PackRefsMode FALSE = (PackRefsMode)new PackRefsMode().Init("FALSE", 0);

		/*
		 * Pack all refs except symbolic refs.
		 */
		public static readonly PackRefsMode TRUE = (PackRefsMode)new PackRefsMode().Init("TRUE", 1);

		/*
		 * Pack all refs except symbolic refs within all non-bare repositories.
		 */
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

	/*
	 * Create a new gc configuration from the passed configuration.
	 *
	 * @param rc
	 *            git configuration
	 */
	public GcConfig(Config rc) {
		this.packRefs = rc.GetEnum<GcConfig.PackRefsMode>(ConfigConstants.CONFIG_GC_SECTION, null, ConfigConstants.CONFIG_KEY_PACK_REFS, GcConfig.PackRefsMode.TRUE);
	}

	/*
	 * Create a new gc configuration with the given settings.
	 *
	 * @param packRefs
	 *            whether to pack refs during gc
	 */
	public GcConfig(GcConfig.PackRefsMode packRefs) {
		this.packRefs = packRefs;
	}

	/*
	 * Get the pack refs mode configuring which refs to pack during gc.
	 *
	 * @return the pack refs mode configuring which refs to pack during gc.
	 */
	public virtual GcConfig.PackRefsMode GetPackRefs() {
		return packRefs;
	}
}
