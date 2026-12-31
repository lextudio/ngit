/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2009, Yann Simon <yann.simon.fr@gmail.com>
 * Copyright (C) 2012, Daniel Megert <daniel_megert@ch.ibm.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using Config = NGit.Config;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using IMonotonicClock = NGit.Util.Time.IMonotonicClock;
using JGitText = NGit.Internal.JGitText;
using MonotonicSystemClock = NGit.Util.Time.MonotonicSystemClock;
using ObjectChecker = NGit.ObjectChecker;
using StoredConfig = NGit.StoredConfig;
using UserConfigFile = NGit.Storage.File.UserConfigFile;

/// <summary>Interface to read values from the system.</summary>
/// <remarks>
/// When writing unit tests, extending this interface with a custom class
/// permits to simulate an access to a system variable or property and
/// permits to control the user's global configuration.
/// </remarks>
public abstract class SystemReader {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log;

	private static readonly SystemReader DEFAULT;

	private static bool? isMacOS;

	private static bool? isWindows;

	private static bool? isLinux;

	private static bool? isAndroid;

	[Sharpen.JavaName("GIT_TRACE_PERFORMANCE")] private const string GitTracePerformance = "GIT_TRACE_PERFORMANCE";

	//$NON-NLS-1$
	private static readonly bool performanceTrace;

	private static bool InitPerformanceTrace() {
		string val = JavaSystem.Getenv(GitTracePerformance);
		if (val == null) {
			val = JavaSystem.Getenv(GitTracePerformance);
		}
		if (val != null) {
			return Boolean.ValueOf(val).BooleanValue();
		}
		return false;
	}

	internal class Default : SystemReader {
		internal volatile string hostname;

		public override string Getenv(string variable) {
			return JavaSystem.Getenv(variable);
		}

		public override string GetProperty(string key) {
			return JavaSystem.GetProperty(key);
		}

		internal sealed class FileBasedConfig_1 : FileBasedConfig {
			internal FileBasedConfig_1(SystemReader.Default outer_, Config base0_, File base1_, FS base2_) : base(base0_, base1_, base2_) {
				this.outer_ = outer_;
			}

			public override void Load() {
				// empty, do not load
			}

			public override bool IsOutdated {
				get {
					// regular class would bomb here
					return false;
				}
			}

			internal readonly SystemReader.Default outer_;
		}

		public override FileBasedConfig OpenSystemConfig(Config parent, FS fs) {
			if (StringUtils.IsEmptyOrNull(Getenv(Constants.GitConfigNosystemKey))) {
				File configFile = fs.GitSystemConfig;
				if (configFile != null) {
					return new FileBasedConfig(parent, configFile, fs);
				}
			}
			return new FileBasedConfig_1(this, parent, null, fs);
		}

		public override FileBasedConfig OpenUserConfig(Config parent, FS fs) {
			File homeFile = new File(fs.UserHome(), ".gitconfig");
			//$NON-NLS-1$
			Path xdgPath = GetXdgConfigDirectory(fs);
			if (xdgPath != null) {
				Path configPath = xdgPath.Resolve("git").Resolve(Constants.Config);
				return new UserConfigFile(parent, homeFile, configPath.ToFile(), fs);
			}
			return new FileBasedConfig(parent, homeFile, fs);
		}

		public override FileBasedConfig OpenJGitConfig(Config parent, FS fs) {
			Path xdgPath = GetXdgConfigDirectory(fs);
			if (xdgPath != null) {
				Path configPath = xdgPath.Resolve("jgit").Resolve(Constants.Config);
				return new FileBasedConfig(parent, configPath.ToFile(), fs);
			}
			return new FileBasedConfig(parent, new File(fs.UserHome(), ".jgitconfig"), fs);
			//$NON-NLS-1$
		}

		public override string Hostname {
			get {
				if (hostname == null) {
					try {
						InetAddress localMachine = InetAddress.GetLocalHost();
						hostname = localMachine.GetCanonicalHostName();
					}
					catch (UnknownHostException e) {
						// we do nothing
						hostname = "localhost";
						//$NON-NLS-1$
					}
					System.Diagnostics.Debug.Assert(hostname != null);
				}
				return hostname;
			}
		}

		public override long CurrentTime => JavaSystem.CurrentTimeMillis();

		public override Instant Now() {
			return Instant.Now();
		}

		public override int GetTimezone(long when) {
			return TimeZone.GetOffset(when) / (60 * 1000);
		}
	}

	/// <summary>
	/// Delegating SystemReader. Reduces boiler-plate code applications need to
	/// implement when overriding only a few of the SystemReader's methods.
	/// </summary>
	public class Delegate : SystemReader {
		internal readonly SystemReader @delegate;

		/// <summary>Create a delegating system reader</summary>
		/// <param name="delegate">the system reader to delegate to</param>
		public Delegate(SystemReader @delegate) {
			this.@delegate = @delegate;
		}

		public override string Hostname => @delegate.Hostname;

		public override string Getenv(string variable) {
			return @delegate.Getenv(variable);
		}

		public override string GetProperty(string key) {
			return @delegate.GetProperty(key);
		}

		public override FileBasedConfig OpenUserConfig(Config parent, FS fs) {
			return @delegate.OpenUserConfig(parent, fs);
		}

		public override FileBasedConfig OpenSystemConfig(Config parent, FS fs) {
			return @delegate.OpenSystemConfig(parent, fs);
		}

		public override FileBasedConfig OpenJGitConfig(Config parent, FS fs) {
			return @delegate.OpenJGitConfig(parent, fs);
		}

		public override long CurrentTime => @delegate.CurrentTime;

		public override Instant Now() {
			return @delegate.Now();
		}

		public override int GetTimezone(long when) {
			return @delegate.GetTimezone(when);
		}

		public override ZoneOffset GetTimeZoneAt(Instant when) {
			return @delegate.GetTimeZoneAt(when);
		}
	}

	private static volatile SystemReader INSTANCE;

	/// <summary>Get the current SystemReader instance</summary>
	/// <returns>the current SystemReader instance.</returns>
	public static SystemReader GetInstance() {
		return INSTANCE;
	}

	/// <summary>Set a new SystemReader instance to use when accessing properties.</summary>
	/// <param name="newReader">
	/// the new instance to use when accessing properties, or null for
	///            the default instance.
	/// </param>
	public static void SetInstance(SystemReader newReader) {
		isMacOS = null;
		isWindows = null;
		isLinux = null;
		if (newReader == null) {
			INSTANCE = DEFAULT;
		}
		else {
			newReader.Init();
			INSTANCE = newReader;
		}
	}

	private ObjectChecker platformChecker;

	private AtomicReference<FileBasedConfig> systemConfig = new AtomicReference<FileBasedConfig>();

	private AtomicReference<FileBasedConfig> userConfig = new AtomicReference<FileBasedConfig>();

	private AtomicReference<FileBasedConfig> jgitConfig = new AtomicReference<FileBasedConfig>();

	private volatile Charset defaultCharset;

	private void Init() {
		// Creating ObjectChecker must be deferred. Unit tests change
		// behavior of is{Windows,MacOS} in constructor of subclass.
		if (platformChecker == null) {
			SetPlatformChecker();
		}
	}

	/// <summary>Should be used in tests when the platform is explicitly changed.</summary>
	protected internal void SetPlatformChecker() {
		platformChecker = (new ObjectChecker()).SetSafeForWindows(IsWindows).SetSafeForMacOS(IsMacOS);
	}

	/// <summary>
	/// Gets the hostname of the local host. If no hostname can be found, the
	/// hostname is set to the default value "localhost".
	/// </summary>
	/// <value>the canonical hostname</value>
	public abstract string Hostname { get; }

	/// <summary>Get value of the system variable</summary>
	/// <param name="variable">system variable to read</param>
	/// <returns>value of the system variable</returns>
	public abstract string Getenv(string variable);

	/// <summary>Get value of the system property</summary>
	/// <param name="key">of the system property to read</param>
	/// <returns>value of the system property</returns>
	public abstract string GetProperty(string key);

	/// <summary>
	/// Open the git configuration found in the user home. Use
	/// <see cref="SystemReader.UserConfig"/> to get the current git configuration in the user
	/// home since it manages automatic reloading when the gitconfig file was
	/// modified and avoids unnecessary reloads.
	/// </summary>
	/// <param name="parent">a config with values not found directly in the returned config</param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <returns>the git configuration found in the user home</returns>
	public abstract FileBasedConfig OpenUserConfig(Config parent, FS fs);

	/// <summary>
	/// Open the gitconfig configuration found in the system-wide "etc"
	/// directory. Use <see cref="SystemReader.SystemConfig"/> to get the current system-wide
	/// git configuration since it manages automatic reloading when the gitconfig
	/// file was modified and avoids unnecessary reloads.
	/// </summary>
	/// <param name="parent">
	/// a config with values not found directly in the returned
	///            config. Null is a reasonable value here.
	/// </param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <returns>
	/// the gitconfig configuration found in the system-wide "etc"
	///         directory
	/// </returns>
	public abstract FileBasedConfig OpenSystemConfig(Config parent, FS fs);

	/// <summary>
	/// Open the jgit configuration located at $XDG_CONFIG_HOME/jgit/config. Use
	/// <see cref="SystemReader.JGitConfig"/> to get the current jgit configuration in the
	/// user home since it manages automatic reloading when the jgit config file
	/// was modified and avoids unnecessary reloads.
	/// </summary>
	/// <param name="parent">a config with values not found directly in the returned config</param>
	/// <param name="fs">
	/// the file system abstraction which will be necessary to perform
	///            certain file system operations.
	/// </param>
	/// <returns>the jgit configuration located at $XDG_CONFIG_HOME/jgit/config</returns>
	public abstract FileBasedConfig OpenJGitConfig(Config parent, FS fs);

	/// <summary>
	/// Get the git configuration found in the user home. The configuration will
	/// be reloaded automatically if the configuration file was modified. Also
	/// reloads the system config if the system config file was modified. If the
	/// configuration file wasn't modified returns the cached configuration.
	/// </summary>
	/// <value>the git configuration found in the user home</value>
	/// <exception cref="ConfigInvalidException">if configuration is invalid</exception>
	/// <exception cref="System.IO.IOException">if something went wrong when reading files</exception>
	public virtual StoredConfig UserConfig {
		get {
			FileBasedConfig c = userConfig.Get();
			if (c == null) {
				userConfig.CompareAndSet(null, OpenUserConfig(SystemConfig, FS.Detected));
				c = userConfig.Get();
			}
			// on the very first call this will check a second time if the system
			// config is outdated
			UpdateAll(c);
			return c;
		}
	}

	/// <summary>
	/// Get the jgit configuration located at $XDG_CONFIG_HOME/jgit/config. The
	/// configuration will be reloaded automatically if the configuration file
	/// was modified. If the configuration file wasn't modified returns the
	/// cached configuration.
	/// </summary>
	/// <value>the jgit configuration located at $XDG_CONFIG_HOME/jgit/config</value>
	/// <exception cref="ConfigInvalidException">if configuration is invalid</exception>
	/// <exception cref="System.IO.IOException">if something went wrong when reading files</exception>
	public virtual StoredConfig JGitConfig {
		get {
			FileBasedConfig c = jgitConfig.Get();
			if (c == null) {
				jgitConfig.CompareAndSet(null, OpenJGitConfig(null, FS.Detected));
				c = jgitConfig.Get();
			}
			UpdateAll(c);
			return c;
		}
	}

	/// <summary>
	/// Get the gitconfig configuration found in the system-wide "etc" directory.
	/// The configuration will be reloaded automatically if the configuration
	/// file was modified otherwise returns the cached system level config.
	/// </summary>
	/// <value>
	/// the gitconfig configuration found in the system-wide "etc"
	///         directory
	/// </value>
	/// <exception cref="ConfigInvalidException">if configuration is invalid</exception>
	/// <exception cref="System.IO.IOException">if something went wrong when reading files</exception>
	public virtual StoredConfig SystemConfig {
		get {
			FileBasedConfig c = systemConfig.Get();
			if (c == null) {
				systemConfig.CompareAndSet(null, OpenSystemConfig(JGitConfig, FS.Detected));
				c = systemConfig.Get();
			}
			UpdateAll(c);
			return c;
		}
	}

	/// <summary>
	/// Gets the directory denoted by environment variable XDG_CONFIG_HOME. If
	/// the variable is not set or empty, return a path for
	/// <c>$HOME/.config</c>.
	/// </summary>
	/// <param name="fileSystem"><see cref="FS"/> to get the user's home directory</param>
	/// <returns>
	/// a <c>Path</c> denoting the directory, which may exist or not, or
	///         <c>null</c> if the environment variable is not set and there is
	///         no home directory, or the path is invalid.
	/// </returns>
	public virtual Path GetXdgConfigDirectory(FS fileSystem) {
		string configHomePath = Getenv(Constants.XdgConfigHome);
		if (StringUtils.IsEmptyOrNull(configHomePath)) {
			File home = fileSystem.UserHome();
			if (home == null) {
				return null;
			}
			configHomePath = (new File(home, ".config")).GetAbsolutePath();
			//$NON-NLS-1$
		}
		try {
			return global::Sharpen.Paths.Get(configHomePath);
		}
		catch (InvalidPathException e) {
			Log.Error(JGitText.Get().logXDGConfigHomeInvalid, configHomePath, e);
		}
		return null;
	}

	/// <summary>
	/// Gets the directory denoted by environment variable XDG_CACHE_HOME. If
	/// the variable is not set or empty, return a path for
	/// <c>$HOME/.cache</c>.
	/// </summary>
	/// <param name="fileSystem"><see cref="FS"/> to get the user's home directory</param>
	/// <returns>
	/// a <c>Path</c> denoting the directory, which may exist or not, or
	///         <c>null</c> if the environment variable is not set and there is
	///         no home directory, or the path is invalid.
	/// </returns>
	public virtual Path GetXdgCacheDirectory(FS fileSystem) {
		string cacheHomePath = Getenv(Constants.XdgCacheHome);
		if (StringUtils.IsEmptyOrNull(cacheHomePath)) {
			File home = fileSystem.UserHome();
			if (home == null) {
				return null;
			}
			cacheHomePath = (new File(home, ".cache")).GetAbsolutePath();
			//$NON-NLS-1$
		}
		try {
			return global::Sharpen.Paths.Get(cacheHomePath);
		}
		catch (InvalidPathException e) {
			Log.Error(JGitText.Get().logXDGCacheHomeInvalid, cacheHomePath, e);
		}
		return null;
	}

	/// <summary>Update config and its parents if they seem modified</summary>
	/// <param name="config">configuration to reload if outdated</param>
	/// <exception cref="ConfigInvalidException">if configuration is invalid</exception>
	/// <exception cref="System.IO.IOException">if something went wrong when reading files</exception>
	private void UpdateAll(Config config) {
		if (config == null) {
			return;
		}
		UpdateAll(config.BaseConfig);
		if (config is FileBasedConfig) {
			FileBasedConfig cfg = (FileBasedConfig)config;
			if (cfg.IsOutdated) {
				Log.Debug("loading config {}", cfg);
				//$NON-NLS-1$
				cfg.Load();
			}
		}
	}

	/// <summary>Get the current system time</summary>
	/// <value>the current system time</value>
	/// <remarks>Deprecated. Use <see cref="SystemReader.Now"/></remarks>
	public abstract long CurrentTime { get; }

	/// <summary>Get the current system time</summary>
	/// <returns>the current system time</returns>
	public virtual Instant Now() {
		// Subclasses overriding getCurrentTime should keep working
		// TODO(ifrade): Once we remove getCurrentTime, use Instant.now()
		return Instant.OfEpochMilli(CurrentTime);
	}

	/// <summary>Get "now" as civil time, in the System timezone</summary>
	/// <returns>the current system time</returns>
	public virtual LocalDateTime CivilNow() {
		return LocalDateTime.OfInstant(Now(), TimeZoneId);
	}

	/// <summary>Get clock instance preferred by this system.</summary>
	/// <value>clock instance preferred by this system.</value>
	public virtual IMonotonicClock Clock => new MonotonicSystemClock();

	/// <summary>Get the local time zone</summary>
	/// <param name="when">a system timestamp</param>
	/// <returns>the local time zone</returns>
	/// <remarks>Deprecated. Use <see cref="SystemReader.GetTimeZoneAt"/> instead.</remarks>
	public abstract int GetTimezone(long when);

	/// <summary>Get the local time zone offset at "when" time</summary>
	/// <param name="when">a system timestamp</param>
	/// <returns>the local time zone</returns>
	public virtual ZoneOffset GetTimeZoneAt(Instant when) {
		return TimeZoneId.GetRules().GetOffset(when);
	}

	/// <summary>Get system time zone, possibly mocked for testing</summary>
	/// <value>system time zone, possibly mocked for testing</value>
	/// <remarks>Deprecated. Use <see cref="SystemReader.TimeZoneId"/></remarks>
	public virtual global::Sharpen.TimeZone TimeZone => global::Sharpen.TimeZone.GetDefault();

	/// <summary>Get system time zone, possibly mocked for testing</summary>
	/// <value>system time zone, possibly mocked for testing</value>
	public virtual ZoneId TimeZoneId => ZoneId.SystemDefault();

	/// <summary>Get the locale to use</summary>
	/// <value>the locale to use</value>
	public virtual global::Sharpen.Locale Locale => global::Sharpen.Locale.GetDefault();

	/// <summary>Retrieves the default <c>Charset</c> depending on the system locale.</summary>
	/// <value>the <c>Charset</c></value>
	/// <seealso href="https://openjdk.java.net/jeps/400"/>
	public virtual Charset DefaultCharset {
		get {
			Charset result = defaultCharset;
			if (result == null) {
				// JEP 400: Java 18 populates this system property.
				string encoding = GetProperty("native.encoding");
				//$NON-NLS-1$
				try {
					if (!StringUtils.IsEmptyOrNull(encoding)) {
						result = Charset.ForName(encoding);
					}
				}
				catch (IllegalCharsetNameException e) {
					Log.Error(JGitText.Get().logInvalidDefaultCharset, encoding);
				}
				catch (UnsupportedCharsetException e) {
					Log.Error(JGitText.Get().logInvalidDefaultCharset, encoding);
				}
				if (result == null) {
					// This is always UTF-8 on Java >= 18.
					result = Charset.DefaultCharset();
				}
				defaultCharset = result;
			}
			return result;
		}
	}

	/// <summary>Returns a simple date format instance as specified by the given pattern.</summary>
	/// <param name="pattern">
	/// the pattern as defined in
	///            <c>java.text.SimpleDateFormat.SimpleDateFormat(String)</c>
	/// </param>
	/// <returns>the simple date format</returns>
	public virtual SimpleDateFormat GetSimpleDateFormat(string pattern) {
		return new SimpleDateFormat(pattern);
	}

	/// <summary>Returns a simple date format instance as specified by the given pattern.</summary>
	/// <param name="pattern">
	/// the pattern as defined in
	///            <c>java.text.SimpleDateFormat.SimpleDateFormat(String)</c>
	/// </param>
	/// <param name="locale">locale to be used for the <c>SimpleDateFormat</c></param>
	/// <returns>the simple date format</returns>
	public virtual SimpleDateFormat GetSimpleDateFormat(string pattern, global::Sharpen.Locale locale) {
		return new SimpleDateFormat(pattern, locale);
	}

	/// <summary>Returns a date/time format instance for the given styles.</summary>
	/// <param name="dateStyle">
	/// the date style as specified in
	///            <c>java.text.DateFormat.getDateTimeInstance(int, int)</c>
	/// </param>
	/// <param name="timeStyle">
	/// the time style as specified in
	///            <c>java.text.DateFormat.getDateTimeInstance(int, int)</c>
	/// </param>
	/// <returns>the date format</returns>
	public virtual DateFormat GetDateTimeInstance(int dateStyle, int timeStyle) {
		return DateFormat.GetDateTimeInstance(dateStyle, timeStyle);
	}

	/// <summary>Whether we are running on Windows.</summary>
	/// <value>true if we are running on Windows.</value>
	public virtual bool IsWindows {
		get {
			if (isWindows == null) {
				string osDotName = OsName;
				isWindows = Boolean.ValueOf(osDotName.StartsWithOrdinal("Windows"));
				//$NON-NLS-1$
			}
			return isWindows.BooleanValue();
		}
	}

	/// <summary>Whether we are running on Mac OS X</summary>
	/// <value>true if we are running on Mac OS X</value>
	public virtual bool IsMacOS {
		get {
			if (isMacOS == null) {
				string osDotName = OsName;
				isMacOS = Boolean.ValueOf("Mac OS X".Equals(osDotName) || "Darwin".Equals(osDotName));
				//$NON-NLS-1$ //$NON-NLS-2$
			}
			return isMacOS.BooleanValue();
		}
	}

	/// <summary>Whether we are running on Linux.</summary>
	/// <value>true if we are running on Linux.</value>
	public virtual bool IsLinux {
		get {
			if (isLinux == null) {
				string osname = OsName;
				isLinux = Boolean.ValueOf(osname.ToLowerCase().StartsWithOrdinal("linux"));
				//$NON-NLS-1$
			}
			return isLinux.BooleanValue();
		}
	}

	/// <summary>Whether we are running on Android.</summary>
	/// <value>true if we are running on Android.</value>
	public virtual bool IsAndroid {
		get {
			if (isAndroid == null) {
				string vendor = GetProperty("java.vendor");
				//$NON-NLS-1$
				if (vendor == null) {
					isAndroid = Boolean.FALSE;
				}
				else {
					isAndroid = Boolean.ValueOf(vendor.ToLowerCase().Contains("android"));
					//$NON-NLS-1$
				}
			}
			return isAndroid.BooleanValue();
		}
	}

	/// <summary>Whether performance trace is enabled</summary>
	/// <value>whether performance trace is enabled</value>
	public virtual bool IsPerformanceTraceEnabled => performanceTrace;

	private string OsName {
		get {
			return GetProperty("os.name");
			//$NON-NLS-1$
		}
	}

	/// <summary>Check tree path entry for validity.</summary>
	/// <param name="path">path string to scan.</param>
	/// <exception cref="CorruptObjectException">path is invalid.</exception>
	/// <remarks>Scans a multi-directory path string such as <c>"src/main.c"</c>.</remarks>
	public virtual void CheckPath(string path) {
		platformChecker.CheckPath(path);
	}

	/// <summary>Check tree path entry for validity.</summary>
	/// <param name="path">path string to scan.</param>
	/// <exception cref="CorruptObjectException">path is invalid.</exception>
	/// <remarks>Scans a multi-directory path string such as <c>"src/main.c"</c>.</remarks>
	public virtual void CheckPath(byte[] path) {
		platformChecker.CheckPath(path, 0, path.Length);
	}

	static SystemReader() {
		Log = LoggerFactory.GetLogger(typeof(SystemReader));
		performanceTrace = InitPerformanceTrace();
		{
			SystemReader r = new SystemReader.Default();
			r.Init();
			DEFAULT = r;
		}
		INSTANCE = DEFAULT;
	}
}
