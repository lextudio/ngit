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
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(CoreConfig));

	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	public static readonly Config.SectionParser<CoreConfig> KEY = new Config.SectionParserLambda<CoreConfig>((a0_) => new CoreConfig(a0_));

	/// <summary>Permissible values for <c>core.autocrlf</c>.</summary>
	public class AutoCRLF : Sharpen.Enum {
		/// <summary>Automatic CRLF-&gt;LF conversion is disabled.</summary>
		public static readonly AutoCRLF FALSE = (AutoCRLF)new AutoCRLF().Init("FALSE", 0);

		/// <summary>Automatic CRLF-&gt;LF conversion is enabled.</summary>
		public static readonly AutoCRLF TRUE = (AutoCRLF)new AutoCRLF().Init("TRUE", 1);

		/// <summary>CRLF-&gt;LF performed, but no LF-&gt;CRLF.</summary>
		public static readonly AutoCRLF INPUT = (AutoCRLF)new AutoCRLF().Init("INPUT", 2);

		private static readonly AutoCRLF[] values_ = { FALSE, TRUE, INPUT };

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
		public static readonly EOL CRLF = (EOL)new EOL().Init("CRLF", 0);

		/// <summary>Check in with LF, check out without conversion.</summary>
		public static readonly EOL LF = (EOL)new EOL().Init("LF", 1);

		/// <summary>Use the platform's native line ending.</summary>
		public static readonly EOL NATIVE = (EOL)new EOL().Init("NATIVE", 2);

		private static readonly EOL[] values_ = { CRLF, LF, NATIVE };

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
		public static readonly EolStreamType TEXT_CRLF = (EolStreamType)new EolStreamType().Init("TEXT_CRLF", 0);

		/// <summary>Convert to LF without binary detection.</summary>
		public static readonly EolStreamType TEXT_LF = (EolStreamType)new EolStreamType().Init("TEXT_LF", 1);

		/// <summary>Convert to CRLF with binary detection.</summary>
		public static readonly EolStreamType AUTO_CRLF = (EolStreamType)new EolStreamType().Init("AUTO_CRLF", 2);

		/// <summary>Convert to LF with binary detection.</summary>
		public static readonly EolStreamType AUTO_LF = (EolStreamType)new EolStreamType().Init("AUTO_LF", 3);

		/// <summary>Do not convert.</summary>
		public static readonly EolStreamType DIRECT = (EolStreamType)new EolStreamType().Init("DIRECT", 4);

		private static readonly EolStreamType[] values_ = { TEXT_CRLF, TEXT_LF, AUTO_CRLF, AUTO_LF, DIRECT };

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
		public static readonly CheckStat MINIMAL = (CheckStat)new CheckStat().Init("MINIMAL", 0);

		/// <summary>
		/// Check as much of the dircache stat info as possible. Implementation
		/// limits may apply.
		/// </summary>
		public static readonly CheckStat DEFAULT = (CheckStat)new CheckStat().Init("DEFAULT", 1);

		private static readonly CheckStat[] values_ = { MINIMAL, DEFAULT };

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
		public static readonly LogRefUpdates FALSE = (LogRefUpdates)new LogRefUpdates().Init("FALSE", 0);

		/// <summary>
		/// Create ref logs for refs/heads/**, refs/remotes/**, refs/notes/**,
		/// and for HEAD. Default for non-bare repositories.
		/// </summary>
		public static readonly LogRefUpdates TRUE = (LogRefUpdates)new LogRefUpdates().Init("TRUE", 1);

		/// <summary>Create ref logs for all refs/** and for HEAD.</summary>
		public static readonly LogRefUpdates ALWAYS = (LogRefUpdates)new LogRefUpdates().Init("ALWAYS", 2);

		private static readonly LogRefUpdates[] values_ = { FALSE, TRUE, ALWAYS };

		public static LogRefUpdates[] Values() {
			return (LogRefUpdates[])values_.Clone();
		}

		public static LogRefUpdates ValueOf(string name) {
			return (LogRefUpdates)Sharpen.Enum.ValueOf(typeof(LogRefUpdates), name);
		}
	}

	/// <summary>Default value of commit graph enable option:</summary>
	public const bool DEFAULT_COMMIT_GRAPH_ENABLE = false;

	/// <summary>Default value of multipack index enable option:</summary>
	public const bool DEFAULT_MULTIPACK_INDEX_ENABLE = false;

	/// <summary>Permissible values for <c>core.trustPackedRefsStat</c>.</summary>
	/// <remarks>Deprecated. use <see cref="CoreConfig.TrustStat"/> instead</remarks>
	public class TrustPackedRefsStat : Sharpen.Enum {
		/// <summary>Do not trust file attributes of the packed-refs file.</summary>
		public static readonly TrustPackedRefsStat NEVER = (TrustPackedRefsStat)new TrustPackedRefsStat().Init("NEVER", 0);

		/// <summary>Trust file attributes of the packed-refs file.</summary>
		public static readonly TrustPackedRefsStat ALWAYS = (TrustPackedRefsStat)new TrustPackedRefsStat().Init("ALWAYS", 1);

		/// <summary>
		/// Open and close the packed-refs file to refresh its file attributes
		/// and then trust it.
		/// </summary>
		public static readonly TrustPackedRefsStat AFTER_OPEN = (TrustPackedRefsStat)new TrustPackedRefsStat().Init("AFTER_OPEN", 2);

		/// <summary><c>core.trustPackedRefsStat</c> defaults to this when it is not set</summary>
		public static readonly TrustPackedRefsStat UNSET = (TrustPackedRefsStat)new TrustPackedRefsStat().Init("UNSET", 3);

		private static readonly TrustPackedRefsStat[] values_ = { NEVER, ALWAYS, AFTER_OPEN, UNSET };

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
		public static readonly TrustLooseRefStat ALWAYS = (TrustLooseRefStat)new TrustLooseRefStat().Init("ALWAYS", 0);

		/// <summary>
		/// Open and close parent directories of the loose ref file until the
		/// repository root to refresh its file attributes and then trust it.
		/// </summary>
		public static readonly TrustLooseRefStat AFTER_OPEN = (TrustLooseRefStat)new TrustLooseRefStat().Init("AFTER_OPEN", 1);

		private static readonly TrustLooseRefStat[] values_ = { ALWAYS, AFTER_OPEN };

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
		public static readonly TrustStat NEVER = (TrustStat)new TrustStat().Init("NEVER", 0);

		/// <summary>Always trust file attributes of a File.</summary>
		public static readonly TrustStat ALWAYS = (TrustStat)new TrustStat().Init("ALWAYS", 1);

		/// <summary>
		/// Open and close the File to refresh its file attributes
		/// and then trust it.
		/// </summary>
		public static readonly TrustStat AFTER_OPEN = (TrustStat)new TrustStat().Init("AFTER_OPEN", 2);

		/// <summary>
		/// Used for specific options to inherit value from value set for
		/// core.trustStat.
		/// </summary>
		public static readonly TrustStat INHERIT = (TrustStat)new TrustStat().Init("INHERIT", 3);

		private static readonly TrustStat[] values_ = { NEVER, ALWAYS, AFTER_OPEN, INHERIT };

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
		public static readonly SymLinks FALSE = (SymLinks)new SymLinks().Init("FALSE", 0);

		/// <summary>Check out symbolic links as links.</summary>
		public static readonly SymLinks TRUE = (SymLinks)new SymLinks().Init("TRUE", 1);

		private static readonly SymLinks[] values_ = { FALSE, TRUE };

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
		public static readonly HideDotFiles FALSE = (HideDotFiles)new HideDotFiles().Init("FALSE", 0);

		/// <summary>Hide add .files.</summary>
		public static readonly HideDotFiles TRUE = (HideDotFiles)new HideDotFiles().Init("TRUE", 1);

		/// <summary>Hide only .git.</summary>
		public static readonly HideDotFiles DOTGITONLY = (HideDotFiles)new HideDotFiles().Init("DOTGITONLY", 2);

		private static readonly HideDotFiles[] values_ = { FALSE, TRUE, DOTGITONLY };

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
		compression = rc.GetInt(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_COMPRESSION, Deflater.DEFAULT_COMPRESSION);
		packIndexVersion = rc.GetInt(ConfigConstants.CONFIG_PACK_SECTION, ConfigConstants.CONFIG_KEY_INDEXVERSION, 2);
		excludesfile = rc.GetString(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_EXCLUDESFILE);
		attributesfile = rc.GetString(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_ATTRIBUTESFILE);
		commitGraph = rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_COMMIT_GRAPH, DEFAULT_COMMIT_GRAPH_ENABLE);
		multiPackIndex = rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_MULTIPACKINDEX, DEFAULT_MULTIPACK_INDEX_ENABLE);
		trustStat = ParseTrustStat(rc);
		trustPackedRefsStat = ParseTrustPackedRefsStat(rc);
		trustLooseRefStat = ParseTrustLooseRefStat(rc);
		trustPackStat = ParseTrustPackFileStat(rc);
		trustLooseObjectStat = ParseTrustLooseObjectFileStat(rc);
		trustTablesListStat = ParseTablesListStat(rc);
	}

	private static CoreConfig.TrustStat ParseTrustStat(Config rc) {
		bool? tfs = rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_TRUSTFOLDERSTAT);
		CoreConfig.TrustStat ts = rc.GetEnum<CoreConfig.TrustStat>(CoreConfig.TrustStat.Values(), ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_TRUST_STAT);
		if (tfs != null) {
			if (ts == null) {
				LOG.Warn(JGitText.Get().deprecatedTrustFolderStat);
				return tfs.BooleanValue() ? CoreConfig.TrustStat.ALWAYS : CoreConfig.TrustStat.NEVER;
			}
			LOG.Warn(JGitText.Get().precedenceTrustConfig);
		}
		if (ts == null) {
			ts = CoreConfig.TrustStat.ALWAYS;
		}
		else if (ts == CoreConfig.TrustStat.INHERIT) {
			LOG.Warn(JGitText.Get().invalidTrustStat);
			ts = CoreConfig.TrustStat.ALWAYS;
		}
		return ts;
	}

	private CoreConfig.TrustStat ParseTrustPackedRefsStat(Config rc) {
		return InheritParseTrustStat(rc, ConfigConstants.CONFIG_KEY_TRUST_PACKED_REFS_STAT);
	}

	private CoreConfig.TrustStat ParseTrustLooseRefStat(Config rc) {
		return InheritParseTrustStat(rc, ConfigConstants.CONFIG_KEY_TRUST_LOOSE_REF_STAT);
	}

	private CoreConfig.TrustStat ParseTrustPackFileStat(Config rc) {
		return InheritParseTrustStat(rc, ConfigConstants.CONFIG_KEY_TRUST_PACK_STAT);
	}

	private CoreConfig.TrustStat ParseTrustLooseObjectFileStat(Config rc) {
		return InheritParseTrustStat(rc, ConfigConstants.CONFIG_KEY_TRUST_LOOSE_OBJECT_STAT);
	}

	private CoreConfig.TrustStat InheritParseTrustStat(Config rc, string key) {
		CoreConfig.TrustStat t = rc.GetEnum<CoreConfig.TrustStat>(ConfigConstants.CONFIG_CORE_SECTION, null, key, CoreConfig.TrustStat.INHERIT);
		return t == CoreConfig.TrustStat.INHERIT ? trustStat : t;
	}

	private CoreConfig.TrustStat ParseTablesListStat(Config rc) {
		CoreConfig.TrustStat t = rc.GetEnum<CoreConfig.TrustStat>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_TRUST_TABLESLIST_STAT, CoreConfig.TrustStat.INHERIT);
		return t == CoreConfig.TrustStat.INHERIT ? trustStat : t;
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
	/// used to store <see cref="Ref"/>s in
	/// <see cref="RefDirectory"/>.
	/// </summary>
	/// <returns>how far we can trust file attributes of packed-refs file.</returns>
	public virtual CoreConfig.TrustStat GetTrustPackedRefsStat() {
		return trustPackedRefsStat;
	}

	/// <summary>
	/// Get how far we can trust file attributes of loose ref files which are
	/// used to store <see cref="Ref"/>s in
	/// <see cref="RefDirectory"/>.
	/// </summary>
	/// <returns>how far we can trust file attributes of loose ref files.</returns>
	public virtual CoreConfig.TrustStat GetTrustLooseRefStat() {
		return trustLooseRefStat;
	}

	/// <summary>
	/// Get how far we can trust file attributes of packed-refs file which is
	/// used to store <see cref="Ref"/>s in
	/// <see cref="RefDirectory"/>.
	/// </summary>
	/// <value>how far we can trust file attributes of packed-refs file.</value>
	public virtual CoreConfig.TrustStat TrustPackStat => trustPackStat;

	/// <summary>
	/// Get how far we can trust file attributes of loose ref files which are
	/// used to store <see cref="Ref"/>s in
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
