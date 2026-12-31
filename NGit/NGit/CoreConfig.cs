/*
 * Copyright (C) 2013, Gunnar Wagenknecht
 * Copyright (C) 2010, Chris Aniszczyk <caniszczyk@gmail.com>
 * Copyright (C) 2009, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using FileReftableDatabase = NGit.Internal.Storage.File.FileReftableDatabase;
using JGitText = NGit.Internal.JGitText;
using RefDirectory = NGit.Internal.Storage.File.RefDirectory;
using Reftable = NGit.Internal.Storage.Reftable.Reftable;

/// <summary>This class keeps git repository core parameters.</summary>
public class CoreConfig {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(CoreConfig));

	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	[Sharpen.JavaName("KEY")] public static readonly Config.ISectionParser<CoreConfig> Key = new Config.SectionParserLambda<CoreConfig>((a0_) => new CoreConfig(a0_));

	/// <summary>Permissible values for <c>core.autocrlf</c>.</summary>
	public class AutoCRLF : Sharpen.Enum {
		/// <summary>Automatic CRLF-&gt;LF conversion is disabled.</summary>
		[Sharpen.JavaName("FALSE")] public static readonly AutoCRLF False = (AutoCRLF)new AutoCRLF().Init("FALSE", 0);

		/// <summary>Automatic CRLF-&gt;LF conversion is enabled.</summary>
		[Sharpen.JavaName("TRUE")] public static readonly AutoCRLF True = (AutoCRLF)new AutoCRLF().Init("TRUE", 1);

		/// <summary>CRLF-&gt;LF performed, but no LF-&gt;CRLF.</summary>
		[Sharpen.JavaName("INPUT")] public static readonly AutoCRLF Input = (AutoCRLF)new AutoCRLF().Init("INPUT", 2);

		private static readonly AutoCRLF[] values_ = { False, True, Input };

		public static AutoCRLF[] Values() {
			return (AutoCRLF[])values_.Clone();
		}

		public static AutoCRLF ValueOf(string name) {
			return (AutoCRLF)Sharpen.Enum.ValueOf(typeof(AutoCRLF), name);
		}
	}

	/// <summary>Permissible values for <c>core.eol</c>.</summary>
	/// <remarks>https://git-scm.com/docs/gitattributes</remarks>
	public class EOL : Sharpen.Enum {
		/// <summary>Check in with LF, check out with CRLF.</summary>
		[Sharpen.JavaName("CRLF")] public static readonly EOL Crlf = (EOL)new EOL().Init("CRLF", 0);

		/// <summary>Check in with LF, check out without conversion.</summary>
		[Sharpen.JavaName("LF")] public static readonly EOL Lf = (EOL)new EOL().Init("LF", 1);

		/// <summary>Use the platform's native line ending.</summary>
		[Sharpen.JavaName("NATIVE")] public static readonly EOL Native = (EOL)new EOL().Init("NATIVE", 2);

		private static readonly EOL[] values_ = { Crlf, Lf, Native };

		public static EOL[] Values() {
			return (EOL[])values_.Clone();
		}

		public static EOL ValueOf(string name) {
			return (EOL)Sharpen.Enum.ValueOf(typeof(EOL), name);
		}
	}

	/// <summary>EOL stream conversion protocol.</summary>
	public class EolStreamType : Sharpen.Enum {
		/// <summary>Convert to CRLF without binary detection.</summary>
		[Sharpen.JavaName("TEXT_CRLF")] public static readonly EolStreamType TextCrlf = (EolStreamType)new EolStreamType().Init("TEXT_CRLF", 0);

		/// <summary>Convert to LF without binary detection.</summary>
		[Sharpen.JavaName("TEXT_LF")] public static readonly EolStreamType TextLf = (EolStreamType)new EolStreamType().Init("TEXT_LF", 1);

		/// <summary>Convert to CRLF with binary detection.</summary>
		[Sharpen.JavaName("AUTO_CRLF")] public static readonly EolStreamType AutoCrlf = (EolStreamType)new EolStreamType().Init("AUTO_CRLF", 2);

		/// <summary>Convert to LF with binary detection.</summary>
		[Sharpen.JavaName("AUTO_LF")] public static readonly EolStreamType AutoLf = (EolStreamType)new EolStreamType().Init("AUTO_LF", 3);

		/// <summary>Do not convert.</summary>
		[Sharpen.JavaName("DIRECT")] public static readonly EolStreamType Direct = (EolStreamType)new EolStreamType().Init("DIRECT", 4);

		private static readonly EolStreamType[] values_ = { TextCrlf, TextLf, AutoCrlf, AutoLf, Direct };

		public static EolStreamType[] Values() {
			return (EolStreamType[])values_.Clone();
		}

		public static EolStreamType ValueOf(string name) {
			return (EolStreamType)Sharpen.Enum.ValueOf(typeof(EolStreamType), name);
		}
	}

	/// <summary>Permissible values for <c>core.checkstat</c>.</summary>
	public class CheckStat : Sharpen.Enum {
		/// <summary>
		/// Only check the size and whole second part of time stamp when
		/// comparing the stat info in the dircache with actual file stat info.
		/// </summary>
		[Sharpen.JavaName("MINIMAL")] public static readonly CheckStat Minimal = (CheckStat)new CheckStat().Init("MINIMAL", 0);

		/// <summary>
		/// Check as much of the dircache stat info as possible. Implementation
		/// limits may apply.
		/// </summary>
		[Sharpen.JavaName("DEFAULT")] public static readonly CheckStat Default = (CheckStat)new CheckStat().Init("DEFAULT", 1);

		private static readonly CheckStat[] values_ = { Minimal, Default };

		public static CheckStat[] Values() {
			return (CheckStat[])values_.Clone();
		}

		public static CheckStat ValueOf(string name) {
			return (CheckStat)Sharpen.Enum.ValueOf(typeof(CheckStat), name);
		}
	}

	/// <summary>Permissible values for <c>core.logAllRefUpdates</c>.</summary>
	public class LogRefUpdates : Sharpen.Enum {
		/// <summary>Don't create ref logs; default for bare repositories.</summary>
		[Sharpen.JavaName("FALSE")] public static readonly LogRefUpdates False = (LogRefUpdates)new LogRefUpdates().Init("FALSE", 0);

		/// <summary>
		/// Create ref logs for refs/heads/**, refs/remotes/**, refs/notes/**,
		/// and for HEAD. Default for non-bare repositories.
		/// </summary>
		[Sharpen.JavaName("TRUE")] public static readonly LogRefUpdates True = (LogRefUpdates)new LogRefUpdates().Init("TRUE", 1);

		/// <summary>Create ref logs for all refs/** and for HEAD.</summary>
		[Sharpen.JavaName("ALWAYS")] public static readonly LogRefUpdates Always = (LogRefUpdates)new LogRefUpdates().Init("ALWAYS", 2);

		private static readonly LogRefUpdates[] values_ = { False, True, Always };

		public static LogRefUpdates[] Values() {
			return (LogRefUpdates[])values_.Clone();
		}

		public static LogRefUpdates ValueOf(string name) {
			return (LogRefUpdates)Sharpen.Enum.ValueOf(typeof(LogRefUpdates), name);
		}
	}

	/// <summary>Default value of commit graph enable option:</summary>
	[Sharpen.JavaName("DEFAULT_COMMIT_GRAPH_ENABLE")] public const bool DefaultCommitGraphEnable = false;

	/// <summary>Default value of multipack index enable option:</summary>
	[Sharpen.JavaName("DEFAULT_MULTIPACK_INDEX_ENABLE")] public const bool DefaultMultipackIndexEnable = false;

	/// <summary>Permissible values for <c>core.trustPackedRefsStat</c>.</summary>
	/// <remarks>Deprecated. use <see cref="CoreConfig.TrustStat"/> instead</remarks>
	public class TrustPackedRefsStat : Sharpen.Enum {
		/// <summary>Do not trust file attributes of the packed-refs file.</summary>
		[Sharpen.JavaName("NEVER")] public static readonly TrustPackedRefsStat Never = (TrustPackedRefsStat)new TrustPackedRefsStat().Init("NEVER", 0);

		/// <summary>Trust file attributes of the packed-refs file.</summary>
		[Sharpen.JavaName("ALWAYS")] public static readonly TrustPackedRefsStat Always = (TrustPackedRefsStat)new TrustPackedRefsStat().Init("ALWAYS", 1);

		/// <summary>
		/// Open and close the packed-refs file to refresh its file attributes
		/// and then trust it.
		/// </summary>
		[Sharpen.JavaName("AFTER_OPEN")] public static readonly TrustPackedRefsStat AfterOpen = (TrustPackedRefsStat)new TrustPackedRefsStat().Init("AFTER_OPEN", 2);

		/// <summary><c>core.trustPackedRefsStat</c> defaults to this when it is not set</summary>
		[Sharpen.JavaName("UNSET")] public static readonly TrustPackedRefsStat Unset = (TrustPackedRefsStat)new TrustPackedRefsStat().Init("UNSET", 3);

		private static readonly TrustPackedRefsStat[] values_ = { Never, Always, AfterOpen, Unset };

		public static TrustPackedRefsStat[] Values() {
			return (TrustPackedRefsStat[])values_.Clone();
		}

		public static TrustPackedRefsStat ValueOf(string name) {
			return (TrustPackedRefsStat)Sharpen.Enum.ValueOf(typeof(TrustPackedRefsStat), name);
		}
	}

	/// <summary>Permissible values for <c>core.trustLooseRefStat</c>.</summary>
	/// <remarks>Deprecated. use <see cref="CoreConfig.TrustStat"/> instead</remarks>
	public class TrustLooseRefStat : Sharpen.Enum {
		/// <summary>Trust file attributes of the loose ref.</summary>
		[Sharpen.JavaName("ALWAYS")] public static readonly TrustLooseRefStat Always = (TrustLooseRefStat)new TrustLooseRefStat().Init("ALWAYS", 0);

		/// <summary>
		/// Open and close parent directories of the loose ref file until the
		/// repository root to refresh its file attributes and then trust it.
		/// </summary>
		[Sharpen.JavaName("AFTER_OPEN")] public static readonly TrustLooseRefStat AfterOpen = (TrustLooseRefStat)new TrustLooseRefStat().Init("AFTER_OPEN", 1);

		private static readonly TrustLooseRefStat[] values_ = { Always, AfterOpen };

		public static TrustLooseRefStat[] Values() {
			return (TrustLooseRefStat[])values_.Clone();
		}

		public static TrustLooseRefStat ValueOf(string name) {
			return (TrustLooseRefStat)Sharpen.Enum.ValueOf(typeof(TrustLooseRefStat), name);
		}
	}

	/// <summary>Values for <c>core.trustXXX</c> options.</summary>
	public class TrustStat : Sharpen.Enum {
		/// <summary>Do not trust file attributes of a File.</summary>
		[Sharpen.JavaName("NEVER")] public static readonly TrustStat Never = (TrustStat)new TrustStat().Init("NEVER", 0);

		/// <summary>Always trust file attributes of a File.</summary>
		[Sharpen.JavaName("ALWAYS")] public static readonly TrustStat Always = (TrustStat)new TrustStat().Init("ALWAYS", 1);

		/// <summary>
		/// Open and close the File to refresh its file attributes
		/// and then trust it.
		/// </summary>
		[Sharpen.JavaName("AFTER_OPEN")] public static readonly TrustStat AfterOpen = (TrustStat)new TrustStat().Init("AFTER_OPEN", 2);

		/// <summary>
		/// Used for specific options to inherit value from value set for
		/// core.trustStat.
		/// </summary>
		[Sharpen.JavaName("INHERIT")] public static readonly TrustStat Inherit = (TrustStat)new TrustStat().Init("INHERIT", 3);

		private static readonly TrustStat[] values_ = { Never, Always, AfterOpen, Inherit };

		public static TrustStat[] Values() {
			return (TrustStat[])values_.Clone();
		}

		public static TrustStat ValueOf(string name) {
			return (TrustStat)Sharpen.Enum.ValueOf(typeof(TrustStat), name);
		}
	}

	private readonly int compression;

	private readonly int packIndexVersion;

	private readonly string excludesfile;

	private readonly string attributesfile;

	private readonly bool commitGraph;

	private readonly bool multiPackIndex;

	private readonly CoreConfig.TrustStat trustStat;

	private readonly CoreConfig.TrustStat trustPackedRefsStat;

	private readonly CoreConfig.TrustStat trustLooseRefStat;

	private readonly CoreConfig.TrustStat trustPackStat;

	private readonly CoreConfig.TrustStat trustLooseObjectStat;

	private readonly CoreConfig.TrustStat trustTablesListStat;

	/// <summary>Options for symlink handling</summary>
	public class SymLinks : Sharpen.Enum {
		/// <summary>Check out symbolic links as plain files .</summary>
		[Sharpen.JavaName("FALSE")] public static readonly SymLinks False = (SymLinks)new SymLinks().Init("FALSE", 0);

		/// <summary>Check out symbolic links as links.</summary>
		[Sharpen.JavaName("TRUE")] public static readonly SymLinks True = (SymLinks)new SymLinks().Init("TRUE", 1);

		private static readonly SymLinks[] values_ = { False, True };

		public static SymLinks[] Values() {
			return (SymLinks[])values_.Clone();
		}

		public static SymLinks ValueOf(string name) {
			return (SymLinks)Sharpen.Enum.ValueOf(typeof(SymLinks), name);
		}
	}

	/// <summary>Options for hiding files whose names start with a period.</summary>
	public class HideDotFiles : Sharpen.Enum {
		/// <summary>Do not hide .files.</summary>
		[Sharpen.JavaName("FALSE")] public static readonly HideDotFiles False = (HideDotFiles)new HideDotFiles().Init("FALSE", 0);

		/// <summary>Hide add .files.</summary>
		[Sharpen.JavaName("TRUE")] public static readonly HideDotFiles True = (HideDotFiles)new HideDotFiles().Init("TRUE", 1);

		/// <summary>Hide only .git.</summary>
		[Sharpen.JavaName("DOTGITONLY")] public static readonly HideDotFiles Dotgitonly = (HideDotFiles)new HideDotFiles().Init("DOTGITONLY", 2);

		private static readonly HideDotFiles[] values_ = { False, True, Dotgitonly };

		public static HideDotFiles[] Values() {
			return (HideDotFiles[])values_.Clone();
		}

		public static HideDotFiles ValueOf(string name) {
			return (HideDotFiles)Sharpen.Enum.ValueOf(typeof(HideDotFiles), name);
		}
	}

	/// <summary>Create a new core configuration from the passed configuration.</summary>
	/// <param name="rc">git configuration</param>
	internal CoreConfig(Config rc) {
		compression = rc.GetInt(ConfigConstants.ConfigCoreSection, ConfigConstants.ConfigKeyCompression, Deflater.DEFAULT_COMPRESSION);
		packIndexVersion = rc.GetInt(ConfigConstants.ConfigPackSection, ConfigConstants.ConfigKeyIndexversion, 2);
		excludesfile = rc.GetString(ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeyExcludesfile);
		attributesfile = rc.GetString(ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeyAttributesfile);
		commitGraph = rc.GetBoolean(ConfigConstants.ConfigCoreSection, ConfigConstants.ConfigCommitGraph, DefaultCommitGraphEnable);
		multiPackIndex = rc.GetBoolean(ConfigConstants.ConfigCoreSection, ConfigConstants.ConfigKeyMultipackindex, DefaultMultipackIndexEnable);
		trustStat = ParseTrustStat(rc);
		trustPackedRefsStat = ParseTrustPackedRefsStat(rc);
		trustLooseRefStat = ParseTrustLooseRefStat(rc);
		trustPackStat = ParseTrustPackFileStat(rc);
		trustLooseObjectStat = ParseTrustLooseObjectFileStat(rc);
		trustTablesListStat = ParseTablesListStat(rc);
	}

	private static CoreConfig.TrustStat ParseTrustStat(Config rc) {
		bool? tfs = rc.GetBoolean(ConfigConstants.ConfigCoreSection, ConfigConstants.ConfigKeyTrustfolderstat);
		CoreConfig.TrustStat ts = rc.GetEnum<CoreConfig.TrustStat>(CoreConfig.TrustStat.Values(), ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeyTrustStat);
		if (tfs != null) {
			if (ts == null) {
				Log.Warn(JGitText.Get().deprecatedTrustFolderStat);
				return tfs.BooleanValue() ? CoreConfig.TrustStat.Always : CoreConfig.TrustStat.Never;
			}
			Log.Warn(JGitText.Get().precedenceTrustConfig);
		}
		if (ts == null) {
			ts = CoreConfig.TrustStat.Always;
		}
		else if (ts == CoreConfig.TrustStat.Inherit) {
			Log.Warn(JGitText.Get().invalidTrustStat);
			ts = CoreConfig.TrustStat.Always;
		}
		return ts;
	}

	private CoreConfig.TrustStat ParseTrustPackedRefsStat(Config rc) {
		return InheritParseTrustStat(rc, ConfigConstants.ConfigKeyTrustPackedRefsStat);
	}

	private CoreConfig.TrustStat ParseTrustLooseRefStat(Config rc) {
		return InheritParseTrustStat(rc, ConfigConstants.ConfigKeyTrustLooseRefStat);
	}

	private CoreConfig.TrustStat ParseTrustPackFileStat(Config rc) {
		return InheritParseTrustStat(rc, ConfigConstants.ConfigKeyTrustPackStat);
	}

	private CoreConfig.TrustStat ParseTrustLooseObjectFileStat(Config rc) {
		return InheritParseTrustStat(rc, ConfigConstants.ConfigKeyTrustLooseObjectStat);
	}

	private CoreConfig.TrustStat InheritParseTrustStat(Config rc, string key) {
		CoreConfig.TrustStat t = rc.GetEnum<CoreConfig.TrustStat>(ConfigConstants.ConfigCoreSection, null, key, CoreConfig.TrustStat.Inherit);
		return t == CoreConfig.TrustStat.Inherit ? trustStat : t;
	}

	private CoreConfig.TrustStat ParseTablesListStat(Config rc) {
		CoreConfig.TrustStat t = rc.GetEnum<CoreConfig.TrustStat>(ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeyTrustTableslistStat, CoreConfig.TrustStat.Inherit);
		return t == CoreConfig.TrustStat.Inherit ? trustStat : t;
	}

	/// <summary>Get the compression level to use when storing loose objects</summary>
	/// <value>The compression level to use when storing loose objects</value>
	public virtual int Compression => compression;

	/// <summary>Get the preferred pack index file format; 0 for oldest possible.</summary>
	/// <value>the preferred pack index file format; 0 for oldest possible.</value>
	public virtual int PackIndexVersion => packIndexVersion;

	/// <summary>Get path of excludesfile</summary>
	/// <value>path of excludesfile</value>
	public virtual string ExcludesFile => excludesfile;

	/// <summary>Get path of attributesfile</summary>
	/// <value>path of attributesfile</value>
	public virtual string AttributesFile => attributesfile;

	/// <summary>
	/// Whether to read the commit-graph file (if it exists) to parse the graph
	/// structure of commits. Default to
	/// <c>org.eclipse.jgit.lib.CoreConfig#DEFAULT_COMMIT_GRAPH_ENABLE</c>.
	/// </summary>
	/// <returns>whether to read the commit-graph file</returns>
	public virtual bool EnableCommitGraph() {
		return commitGraph;
	}

	/// <summary>
	/// Whether to read the multipack index file (if it exists). Default to
	/// <c>org.eclipse.jgit.lib.CoreConfig#DEFAULT_MULTIPACK_INDEX_ENABLE</c>.
	/// </summary>
	/// <returns>
	/// whether to use the multipack index in the repo. If false, just
	///         ignore the multipack index.
	/// </returns>
	public virtual bool UseMultiPackIndex() {
		return multiPackIndex;
	}

	/// <summary>
	/// Get how far we can trust file attributes of packed-refs file which is
	/// used to store <see cref="IRef"/>s in
	/// <see cref="RefDirectory"/>.
	/// </summary>
	/// <returns>how far we can trust file attributes of packed-refs file.</returns>
	public virtual CoreConfig.TrustStat GetTrustPackedRefsStat() {
		return trustPackedRefsStat;
	}

	/// <summary>
	/// Get how far we can trust file attributes of loose ref files which are
	/// used to store <see cref="IRef"/>s in
	/// <see cref="RefDirectory"/>.
	/// </summary>
	/// <returns>how far we can trust file attributes of loose ref files.</returns>
	public virtual CoreConfig.TrustStat GetTrustLooseRefStat() {
		return trustLooseRefStat;
	}

	/// <summary>
	/// Get how far we can trust file attributes of packed-refs file which is
	/// used to store <see cref="IRef"/>s in
	/// <see cref="RefDirectory"/>.
	/// </summary>
	/// <value>how far we can trust file attributes of packed-refs file.</value>
	public virtual CoreConfig.TrustStat TrustPackStat => trustPackStat;

	/// <summary>
	/// Get how far we can trust file attributes of loose ref files which are
	/// used to store <see cref="IRef"/>s in
	/// <see cref="RefDirectory"/>.
	/// </summary>
	/// <value>how far we can trust file attributes of loose ref files.</value>
	public virtual CoreConfig.TrustStat TrustLooseObjectStat => trustLooseObjectStat;

	/// <summary>
	/// Get how far we can trust file attributes of the "tables.list" file which
	/// is used to store the list of filenames of the files storing
	/// <see cref="Reftable"/>s in
	/// <see cref="FileReftableDatabase"/>.
	/// </summary>
	/// <value>how far we can trust file attributes of the "tables.list" file.</value>
	public virtual CoreConfig.TrustStat TrustTablesListStat => trustTablesListStat;
}
