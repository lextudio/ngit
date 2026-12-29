/*
 * Copyright (C) 2008, 2023 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using LazyObjectIdSetFile = NGit.Internal.Storage.File.LazyObjectIdSetFile;
using ObjectChecker = NGit.ObjectChecker;
using ObjectIdSet = NGit.ObjectIdSet;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/*
 * The standard "transfer", "fetch", "protocol", "receive", and "uploadpack"
 * configuration parameters.
 */
public class TransferConfig {
	private const string FSCK = "fsck";

	//$NON-NLS-1$
	/* Key for {@link Config#get(SectionParser)}. */
	public static readonly Config.SectionParser<TransferConfig> KEY = new Config.SectionParserLambda<TransferConfig>((a0_) => new TransferConfig(a0_));

	/*
	 * A git configuration value for how to handle a fsck failure of a particular kind.
	 * Used in e.g. fsck.missingEmail.
	 * @since 4.9
	 */
	public class FsckMode : Sharpen.Enum {
		/*
		 * Treat it as an error (the default).
		 */
		public static readonly FsckMode ERROR = (FsckMode)new FsckMode().Init("ERROR", 0);

		/*
		 * Issue a warning (in fact, jgit treats this like IGNORE, but git itself does warn).
		 */
		public static readonly FsckMode WARN = (FsckMode)new FsckMode().Init("WARN", 1);

		/*
		 * Ignore the error.
		 */
		public static readonly FsckMode IGNORE = (FsckMode)new FsckMode().Init("IGNORE", 2);

		private static readonly FsckMode[] values_ = { ERROR, WARN, IGNORE };

		public static FsckMode[] Values() {
			return (FsckMode[])values_.Clone();
		}

		public static FsckMode ValueOf(string name) {
			return (FsckMode)Sharpen.Enum.ValueOf(typeof(FsckMode), name);
		}
	}

	/*
	 * A git configuration variable for which versions of the Git protocol to
	 * prefer. Used in protocol.version.
	 *
	 * @since 5.9
	 */
	public class ProtocolVersion : Sharpen.Enum {
		/*
		 * Git wire protocol version 0 (the default).
		 */
		public static readonly ProtocolVersion V0 = (ProtocolVersion)new ProtocolVersion("0").Init("V0", 0);

		//$NON-NLS-1$
		/*
		 * Git wire protocol version 2.
		 */
		public static readonly ProtocolVersion V2 = (ProtocolVersion)new ProtocolVersion("2").Init("V2", 1);

		private static readonly ProtocolVersion[] values_ = { V0, V2 };

		public static ProtocolVersion[] Values() {
			return (ProtocolVersion[])values_.Clone();
		}

		public static ProtocolVersion ValueOf(string name) {
			return (ProtocolVersion)Sharpen.Enum.ValueOf(typeof(ProtocolVersion), name);
		}

		//$NON-NLS-1$
		internal readonly string name;

		internal ProtocolVersion(string name) {
			this.name = name;
		}

		/*
		 * Returns version number
		 *
		 * @return string version
		 */
		public virtual string Version() {
			return name;
		}

		internal static TransferConfig.ProtocolVersion Parse(string name) {
			if (name == null) {
				return null;
			}
			foreach (TransferConfig.ProtocolVersion v in Values()) {
				if (v.name.Equals(name)) {
					return v;
				}
			}
			if ("1".Equals(name)) {
				//$NON-NLS-1$
				return V0;
			}
			return null;
		}
	}

	private readonly bool fetchFsck;

	private readonly bool receiveFsck;

	private readonly string fsckSkipList;

	private readonly EnumSet<ObjectChecker.ErrorType> ignore;

	private readonly bool allowInvalidPersonIdent;

	private readonly bool safeForWindows;

	private readonly bool safeForMacOS;

	private readonly bool allowRefInWant;

	private readonly bool allowTipSha1InWant;

	private readonly bool allowReachableSha1InWant;

	private readonly bool allowAnySha1InWant;

	private readonly bool allowFilter;

	private readonly bool allowSidebandAll;

	private readonly bool advertiseSidebandAll;

	private readonly bool advertiseWaitForDone;

	private readonly bool advertiseObjectInfo;

	private readonly bool allowReceiveClientSID;

	internal readonly TransferConfig.ProtocolVersion protocolVersion;

	internal readonly string[] hideRefs;

	/*
	 * Create a configuration honoring the repository's settings.
	 *
	 * @param db
	 *            the repository to read settings from. The repository is not
	 *            retained by the new configuration, instead its settings are
	 *            copied during the constructor.
	 * @since 5.1.4
	 */
	public TransferConfig(Repository db) : this(db.GetConfig()) {
	}

	/*
	 * Create a configuration honoring settings in a
	 * {@link org.eclipse.jgit.lib.Config}.
	 *
	 * @param rc
	 *            the source to read settings from. The source is not retained
	 *            by the new configuration, instead its settings are copied
	 *            during the constructor.
	 * @since 5.1.4
	 */
	public TransferConfig(Config rc) {
		bool fsck = rc.GetBoolean("transfer", "fsckobjects", false);
		fetchFsck = rc.GetBoolean("fetch", "fsckobjects", fsck);
		receiveFsck = rc.GetBoolean("receive", "fsckobjects", fsck);
		fsckSkipList = rc.GetString(FSCK, null, "skipList");
		allowInvalidPersonIdent = rc.GetBoolean(FSCK, "allowInvalidPersonIdent", false);
		safeForWindows = rc.GetBoolean(FSCK, "safeForWindows", SystemReader.GetInstance().IsWindows());
		safeForMacOS = rc.GetBoolean(FSCK, "safeForMacOS", SystemReader.GetInstance().IsMacOS());
		ignore = EnumSet.NoneOf<ObjectChecker.ErrorType>(typeof(ObjectChecker.ErrorType));
		EnumSet<ObjectChecker.ErrorType> set = EnumSet.NoneOf<ObjectChecker.ErrorType>(typeof(ObjectChecker.ErrorType));
		foreach (string key in rc.GetNames(FSCK)) {
			if (StringUtils.EqualsIgnoreCase(key, "skipList") || StringUtils.EqualsIgnoreCase(key, "allowLeadingZeroFileMode") || StringUtils.EqualsIgnoreCase(key, "allowInvalidPersonIdent") || StringUtils.EqualsIgnoreCase(key, "safeForWindows") || StringUtils.EqualsIgnoreCase(key, "safeForMacOS")) {
				continue;
			}
			ObjectChecker.ErrorType id = TransferConfig.FsckKeyNameHolder.Parse(key);
			if (id != null) {
				switch (rc.GetEnum<TransferConfig.FsckMode>(FSCK, null, key, TransferConfig.FsckMode.ERROR).Ordinal()) {
				case 0 /* ERROR */:
					ignore.Remove(id);
					break;
				case 1 /* WARN */:
				case 2 /* IGNORE */:
					ignore.Add(id);
					break;
				}
				set.Add(id);
			}
		}
		if (!set.Contains(ObjectChecker.ErrorType.ZERO_PADDED_FILEMODE) && rc.GetBoolean(FSCK, "allowLeadingZeroFileMode", false)) {
			ignore.Add(ObjectChecker.ErrorType.ZERO_PADDED_FILEMODE);
		}
		allowRefInWant = rc.GetBoolean("uploadpack", "allowrefinwant", false);
		allowTipSha1InWant = rc.GetBoolean("uploadpack", "allowtipsha1inwant", false);
		allowReachableSha1InWant = rc.GetBoolean("uploadpack", "allowreachablesha1inwant", false);
		allowAnySha1InWant = rc.GetBoolean("uploadpack", "allowanysha1inwant", false);
		allowFilter = rc.GetBoolean("uploadpack", "allowfilter", false);
		protocolVersion = TransferConfig.ProtocolVersion.Parse(rc.GetString(ConfigConstants.CONFIG_PROTOCOL_SECTION, null, ConfigConstants.CONFIG_KEY_VERSION));
		hideRefs = rc.GetStringList("uploadpack", null, "hiderefs");
		allowSidebandAll = rc.GetBoolean("uploadpack", "allowsidebandall", false);
		advertiseSidebandAll = rc.GetBoolean("uploadpack", "advertisesidebandall", false);
		advertiseWaitForDone = rc.GetBoolean("uploadpack", "advertisewaitfordone", false);
		advertiseObjectInfo = rc.GetBoolean("uploadpack", "advertiseobjectinfo", false);
		allowReceiveClientSID = rc.GetBoolean("transfer", "advertisesid", false);
	}

	/*
	 * Create checker to verify fetched objects
	 *
	 * @return checker to verify fetched objects, or null if checking is not
	 *         enabled in the repository configuration.
	 * @since 3.6
	 */
	public virtual ObjectChecker NewObjectChecker() {
		return NewObjectChecker(fetchFsck);
	}

	/*
	 * Create checker to verify objects pushed into this repository
	 *
	 * @return checker to verify objects pushed into this repository, or null if
	 *         checking is not enabled in the repository configuration.
	 * @since 4.2
	 */
	public virtual ObjectChecker NewReceiveObjectChecker() {
		return NewObjectChecker(receiveFsck);
	}

	private ObjectChecker NewObjectChecker(bool check) {
		if (!check) {
			return null;
		}
		return (new ObjectChecker()).SetIgnore(ignore).SetAllowInvalidPersonIdent(allowInvalidPersonIdent).SetSafeForWindows(safeForWindows).SetSafeForMacOS(safeForMacOS).SetSkipList(SkipList());
	}

	private ObjectIdSet SkipList() {
		if (fsckSkipList != null && !fsckSkipList.IsEmpty()) {
			return new LazyObjectIdSetFile(new File(fsckSkipList));
		}
		return null;
	}

	/*
	 * Whether to allow clients to request non-advertised tip SHA-1s
	 *
	 * @return allow clients to request non-advertised tip SHA-1s?
	 * @since 3.1
	 */
	public virtual bool IsAllowTipSha1InWant() {
		return allowTipSha1InWant;
	}

	/*
	 * Whether to allow clients to request non-tip SHA-1s
	 *
	 * @return allow clients to request non-tip SHA-1s?
	 * @since 4.1
	 */
	public virtual bool IsAllowReachableSha1InWant() {
		return allowReachableSha1InWant;
	}

	/*
	 * Whether to allow clients to request any SHA-1s
	 *
	 * @return allow clients to request any SHA-1s?
	 * @since 6.5
	 */
	public virtual bool IsAllowAnySha1InWant() {
		return allowAnySha1InWant;
	}

	/*
	 * Whether clients are allowed to specify "filter" line
	 *
	 * @return true if clients are allowed to specify a "filter" line
	 * @since 5.0
	 */
	public virtual bool IsAllowFilter() {
		return allowFilter;
	}

	/*
	 * Whether clients are allowed to specify "want-ref" line
	 *
	 * @return true if clients are allowed to specify a "want-ref" line
	 * @since 5.1
	 */
	public virtual bool IsAllowRefInWant() {
		return allowRefInWant;
	}

	/*
	 * Whether the server accepts sideband-all requests
	 *
	 * @return true if the server accepts sideband-all requests (see
	 *         {{@link #isAdvertiseSidebandAll()} for the advertisement)
	 * @since 5.5
	 */
	public virtual bool IsAllowSidebandAll() {
		return allowSidebandAll;
	}

	/*
	 * Whether to advertise sideband all to the clients
	 *
	 * @return true to advertise sideband all to the clients
	 * @since 5.6
	 */
	public virtual bool IsAdvertiseSidebandAll() {
		return advertiseSidebandAll && allowSidebandAll;
	}

	/*
	 * Whether to advertise wait-for-done all to the clients
	 *
	 * @return true to advertise wait-for-done all to the clients
	 * @since 5.13
	 */
	public virtual bool IsAdvertiseWaitForDone() {
		return advertiseWaitForDone;
	}

	/*
	 * Whether to advertise object-info to all clients
	 *
	 * @return true to advertise object-info to all clients
	 * @since 5.13
	 */
	public virtual bool IsAdvertiseObjectInfo() {
		return advertiseObjectInfo;
	}

	/*
	 * Whether to advertise and receive session-id capability
	 *
	 * @return true to advertise and receive session-id capability
	 * @since 6.4
	 */
	public virtual bool IsAllowReceiveClientSID() {
		return allowReceiveClientSID;
	}

	internal sealed class RefFilter_1 : RefFilter {
		internal RefFilter_1(TransferConfig outer_) {
			this.outer_ = outer_;
		}

		public Map<string, Ref> Filter(Map<string, Ref> refs) {
			Map<string, Ref> result = new HashMap<string, Ref>();
			foreach (Map.Entry<string, Ref> e in refs.EntrySet()) {
				bool add = true;
				foreach (string hide in outer_.hideRefs) {
					if (e.GetKey().Equals(hide) || PrefixMatch(hide, e.GetKey())) {
						add = false;
						break;
					}
				}
				if (add) {
					result.Put(e.GetKey(), e.GetValue());
				}
			}
			return result;
		}

		internal bool PrefixMatch(string p, string s) {
			return p[p.Length - 1] == '/' && s.StartsWithOrdinal(p);
		}

		internal readonly TransferConfig outer_;
	}

	/*
	 * Get {@link org.eclipse.jgit.transport.RefFilter} respecting configured
	 * hidden refs.
	 *
	 * @return {@link org.eclipse.jgit.transport.RefFilter} respecting
	 *         configured hidden refs.
	 * @since 3.1
	 */
	public virtual RefFilter GetRefFilter() {
		if (hideRefs.Length == 0) {
			return RefFilter.DEFAULT;
		}
		return new RefFilter_1(this);
	}

	/*
	 * Like {@code getRefFilter() == RefFilter.DEFAULT}, but faster.
	 *
	 * @return {@code true} if no ref filtering is needed because there
	 *         are no configured hidden refs.
	 */
	internal virtual bool HasDefaultRefFilter() {
		return hideRefs.Length == 0;
	}

	internal class FsckKeyNameHolder {
		internal static readonly Map<string, ObjectChecker.ErrorType> errors;

		internal static ObjectChecker.ErrorType Parse(string key) {
			return errors.Get(StringUtils.ToLowerCase(key));
		}

		internal static string KeyNameFor(string name) {
			StringBuilder r = new StringBuilder(name.Length);
			for (int i = 0; i < name.Length; i++) {
				char c = name[i];
				if (c != '_') {
					r.Append(c);
				}
			}
			return StringUtils.ToLowerCase(r.ToString());
		}

		internal FsckKeyNameHolder() {
		}

		static FsckKeyNameHolder() {
			{
				errors = new HashMap<string, ObjectChecker.ErrorType>();
				foreach (ObjectChecker.ErrorType m in ObjectChecker.ErrorType.Values()) {
					errors.Put(KeyNameFor(m.Name()), m);
				}
			}
		}
	}
}
