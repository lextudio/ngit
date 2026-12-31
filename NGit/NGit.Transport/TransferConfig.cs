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

/// <summary>
/// The standard "transfer", "fetch", "protocol", "receive", and "uploadpack"
/// configuration parameters.
/// </summary>
public class TransferConfig {
	[Sharpen.JavaName("FSCK")] private const string Fsck = "fsck";

	//$NON-NLS-1$
	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	[Sharpen.JavaName("KEY")] public static readonly Config.SectionParser<TransferConfig> Key = new Config.SectionParserLambda<TransferConfig>((a0_) => new TransferConfig(a0_));

	/// <summary>
	/// A git configuration value for how to handle a fsck failure of a particular kind.
	/// Used in e.g. fsck.missingEmail.
	/// </summary>
	public class FsckMode : Sharpen.Enum {
		/// <summary>Treat it as an error (the default).</summary>
		[Sharpen.JavaName("ERROR")] public static readonly FsckMode Error = (FsckMode)new FsckMode().Init("ERROR", 0);

		/// <summary>Issue a warning (in fact, jgit treats this like IGNORE, but git itself does warn).</summary>
		[Sharpen.JavaName("WARN")] public static readonly FsckMode Warn = (FsckMode)new FsckMode().Init("WARN", 1);

		/// <summary>Ignore the error.</summary>
		[Sharpen.JavaName("IGNORE")] public static readonly FsckMode Ignore = (FsckMode)new FsckMode().Init("IGNORE", 2);

		private static readonly FsckMode[] values_ = { Error, Warn, Ignore };

		public static FsckMode[] Values() {
			return (FsckMode[])values_.Clone();
		}

		public static FsckMode ValueOf(string name) {
			return (FsckMode)Sharpen.Enum.ValueOf(typeof(FsckMode), name);
		}
	}

	/// <summary>
	/// A git configuration variable for which versions of the Git protocol to
	/// prefer. Used in protocol.version.
	/// </summary>
	public class ProtocolVersion : Sharpen.Enum {
		/// <summary>Git wire protocol version 0 (the default).</summary>
		public static readonly ProtocolVersion V0 = (ProtocolVersion)new ProtocolVersion("0").Init("V0", 0);

		//$NON-NLS-1$
		/// <summary>Git wire protocol version 2.</summary>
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

		/// <summary>Returns version number</summary>
		/// <returns>string version</returns>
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

	/// <summary>Create a configuration honoring the repository's settings.</summary>
	/// <param name="db">
	/// the repository to read settings from. The repository is not
	///            retained by the new configuration, instead its settings are
	///            copied during the constructor.
	/// </param>
	public TransferConfig(Repository db) : this(db.GetConfig()) {
	}

	/// <summary>
	/// Create a configuration honoring settings in a
	/// <see cref="Config"/>.
	/// </summary>
	/// <param name="rc">
	/// the source to read settings from. The source is not retained
	///            by the new configuration, instead its settings are copied
	///            during the constructor.
	/// </param>
	public TransferConfig(Config rc) {
		bool fsck = rc.GetBoolean("transfer", "fsckobjects", false);
		fetchFsck = rc.GetBoolean("fetch", "fsckobjects", fsck);
		receiveFsck = rc.GetBoolean("receive", "fsckobjects", fsck);
		fsckSkipList = rc.GetString(Fsck, null, "skipList");
		allowInvalidPersonIdent = rc.GetBoolean(Fsck, "allowInvalidPersonIdent", false);
		safeForWindows = rc.GetBoolean(Fsck, "safeForWindows", SystemReader.GetInstance().IsWindows);
		safeForMacOS = rc.GetBoolean(Fsck, "safeForMacOS", SystemReader.GetInstance().IsMacOS);
		ignore = EnumSet.NoneOf<ObjectChecker.ErrorType>(typeof(ObjectChecker.ErrorType));
		EnumSet<ObjectChecker.ErrorType> set = EnumSet.NoneOf<ObjectChecker.ErrorType>(typeof(ObjectChecker.ErrorType));
		foreach (string key in rc.GetNames(Fsck)) {
			if (StringUtils.EqualsIgnoreCase(key, "skipList") || StringUtils.EqualsIgnoreCase(key, "allowLeadingZeroFileMode") || StringUtils.EqualsIgnoreCase(key, "allowInvalidPersonIdent") || StringUtils.EqualsIgnoreCase(key, "safeForWindows") || StringUtils.EqualsIgnoreCase(key, "safeForMacOS")) {
				continue;
			}
			ObjectChecker.ErrorType id = TransferConfig.FsckKeyNameHolder.Parse(key);
			if (id != null) {
				switch (rc.GetEnum<TransferConfig.FsckMode>(Fsck, null, key, TransferConfig.FsckMode.Error).Ordinal()) {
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
		if (!set.Contains(ObjectChecker.ErrorType.ZeroPaddedFilemode) && rc.GetBoolean(Fsck, "allowLeadingZeroFileMode", false)) {
			ignore.Add(ObjectChecker.ErrorType.ZeroPaddedFilemode);
		}
		allowRefInWant = rc.GetBoolean("uploadpack", "allowrefinwant", false);
		allowTipSha1InWant = rc.GetBoolean("uploadpack", "allowtipsha1inwant", false);
		allowReachableSha1InWant = rc.GetBoolean("uploadpack", "allowreachablesha1inwant", false);
		allowAnySha1InWant = rc.GetBoolean("uploadpack", "allowanysha1inwant", false);
		allowFilter = rc.GetBoolean("uploadpack", "allowfilter", false);
		protocolVersion = TransferConfig.ProtocolVersion.Parse(rc.GetString(ConfigConstants.ConfigProtocolSection, null, ConfigConstants.ConfigKeyVersion));
		hideRefs = rc.GetStringList("uploadpack", null, "hiderefs");
		allowSidebandAll = rc.GetBoolean("uploadpack", "allowsidebandall", false);
		advertiseSidebandAll = rc.GetBoolean("uploadpack", "advertisesidebandall", false);
		advertiseWaitForDone = rc.GetBoolean("uploadpack", "advertisewaitfordone", false);
		advertiseObjectInfo = rc.GetBoolean("uploadpack", "advertiseobjectinfo", false);
		allowReceiveClientSID = rc.GetBoolean("transfer", "advertisesid", false);
	}

	/// <summary>Create checker to verify fetched objects</summary>
	/// <returns>
	/// checker to verify fetched objects, or null if checking is not
	///         enabled in the repository configuration.
	/// </returns>
	public virtual ObjectChecker NewObjectChecker() {
		return NewObjectChecker(fetchFsck);
	}

	/// <summary>Create checker to verify objects pushed into this repository</summary>
	/// <returns>
	/// checker to verify objects pushed into this repository, or null if
	///         checking is not enabled in the repository configuration.
	/// </returns>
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

	/// <summary>Whether to allow clients to request non-advertised tip SHA-1s</summary>
	/// <value>allow clients to request non-advertised tip SHA-1s?</value>
	public virtual bool IsAllowTipSha1InWant => allowTipSha1InWant;

	/// <summary>Whether to allow clients to request non-tip SHA-1s</summary>
	/// <value>allow clients to request non-tip SHA-1s?</value>
	public virtual bool IsAllowReachableSha1InWant => allowReachableSha1InWant;

	/// <summary>Whether to allow clients to request any SHA-1s</summary>
	/// <value>allow clients to request any SHA-1s?</value>
	public virtual bool IsAllowAnySha1InWant => allowAnySha1InWant;

	/// <summary>Whether clients are allowed to specify "filter" line</summary>
	/// <value>true if clients are allowed to specify a "filter" line</value>
	public virtual bool IsAllowFilter => allowFilter;

	/// <summary>Whether clients are allowed to specify "want-ref" line</summary>
	/// <value>true if clients are allowed to specify a "want-ref" line</value>
	public virtual bool IsAllowRefInWant => allowRefInWant;

	/// <summary>Whether the server accepts sideband-all requests</summary>
	/// <value>
	/// true if the server accepts sideband-all requests (see
	///         {<see cref="TransferConfig.IsAdvertiseSidebandAll"/> for the advertisement)
	/// @since 5.5
	/// </value>
	public virtual bool IsAllowSidebandAll => allowSidebandAll;

	/// <summary>Whether to advertise sideband all to the clients</summary>
	/// <value>true to advertise sideband all to the clients</value>
	public virtual bool IsAdvertiseSidebandAll => advertiseSidebandAll && allowSidebandAll;

	/// <summary>Whether to advertise wait-for-done all to the clients</summary>
	/// <value>true to advertise wait-for-done all to the clients</value>
	public virtual bool IsAdvertiseWaitForDone => advertiseWaitForDone;

	/// <summary>Whether to advertise object-info to all clients</summary>
	/// <value>true to advertise object-info to all clients</value>
	public virtual bool IsAdvertiseObjectInfo => advertiseObjectInfo;

	/// <summary>Whether to advertise and receive session-id capability</summary>
	/// <value>true to advertise and receive session-id capability</value>
	public virtual bool IsAllowReceiveClientSID => allowReceiveClientSID;

	internal sealed class RefFilter_1 : global::NGit.Transport.RefFilter {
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

	/// <summary>
	/// Get <see cref="global::NGit.Transport.RefFilter"/> respecting configured
	/// hidden refs.
	/// </summary>
	/// <value>
	/// <see cref="global::NGit.Transport.RefFilter"/> respecting
	///         configured hidden refs.
	/// </value>
	public virtual global::NGit.Transport.RefFilter RefFilter {
		get {
			if (hideRefs.Length == 0) {
				return global::NGit.Transport.RefFilter.Default;
			}
			return new RefFilter_1(this);
		}
	}

	/// <summary>Like <c>getRefFilter() == RefFilter.DEFAULT</c>, but faster.</summary>
	/// <returns>
	/// <c>true</c> if no ref filtering is needed because there
	///         are no configured hidden refs.
	/// </returns>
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
