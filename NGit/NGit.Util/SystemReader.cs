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
using Constants = NGit.Constants;
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using JGitText = NGit.Internal.JGitText;
using MonotonicClock = NGit.Util.Time.MonotonicClock;
using MonotonicSystemClock = NGit.Util.Time.MonotonicSystemClock;
using ObjectChecker = NGit.ObjectChecker;
using StoredConfig = NGit.StoredConfig;
using UserConfigFile = NGit.Storage.File.UserConfigFile;

/*
 * Interface to read values from the system.
 * <p>
 * When writing unit tests, extending this interface with a custom class
 * permits to simulate an access to a system variable or property and
 * permits to control the user's global configuration.
 * </p>
 */
public abstract class SystemReader {
	private static readonly Logger LOG;

	private static readonly SystemReader DEFAULT;

	private static bool? isMacOS;

	private static bool? isWindows;

	private static bool? isLinux;

	private static bool? isAndroid;

	private const string GIT_TRACE_PERFORMANCE = "GIT_TRACE_PERFORMANCE";

	//$NON-NLS-1$
	private static readonly bool performanceTrace;

	private static bool InitPerformanceTrace() {
		string val = JavaSystem.Getenv(GIT_TRACE_PERFORMANCE);
		if (val == null) {
			val = JavaSystem.Getenv(GIT_TRACE_PERFORMANCE);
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
			if (StringUtils.IsEmptyOrNull(Getenv(Constants.GIT_CONFIG_NOSYSTEM_KEY))) {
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
				Path configPath = xdgPath.Resolve("git").Resolve(Constants.CONFIG);
				return new UserConfigFile(parent, homeFile, configPath.ToFile(), fs);
			}
			return new FileBasedConfig(parent, homeFile, fs);
		}

		public override FileBasedConfig OpenJGitConfig(Config parent, FS fs) {
			Path xdgPath = GetXdgConfigDirectory(fs);
			if (xdgPath != null) {
				Path configPath = xdgPath.Resolve("jgit").Resolve(Constants.CONFIG);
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

	/*
	 * Delegating SystemReader. Reduces boiler-plate code applications need to
	 * implement when overriding only a few of the SystemReader's methods.
	 *
	 * @since 6.9
	 */
	public class Delegate : SystemReader {
		internal readonly SystemReader @delegate;

		/*
		 * Create a delegating system reader
		 *
		 * @param delegate
		 *            the system reader to delegate to
		 */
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

	/*
	 * Get the current SystemReader instance
	 *
	 * @return the current SystemReader instance.
	 */
	public static SystemReader GetInstance() {
		return INSTANCE;
	}

	/*
	 * Set a new SystemReader instance to use when accessing properties.
	 *
	 * @param newReader
	 *            the new instance to use when accessing properties, or null for
	 *            the default instance.
	 */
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

	/*
	 * Should be used in tests when the platform is explicitly changed.
	 *
	 * @since 3.6
	 */
	protected internal void SetPlatformChecker() {
		platformChecker = (new ObjectChecker()).SetSafeForWindows(IsWindows).SetSafeForMacOS(IsMacOS);
	}

	/*
	 * Gets the hostname of the local host. If no hostname can be found, the
	 * hostname is set to the default value "localhost".
	 *
	 * @return the canonical hostname
	 */
	public abstract string Hostname { get; }

	/*
	 * Get value of the system variable
	 *
	 * @param variable
	 *            system variable to read
	 * @return value of the system variable
	 */
	public abstract string Getenv(string variable);

	/*
	 * Get value of the system property
	 *
	 * @param key
	 *            of the system property to read
	 * @return value of the system property
	 */
	public abstract string GetProperty(string key);

	/*
	 * Open the git configuration found in the user home. Use
	 * {@link #getUserConfig()} to get the current git configuration in the user
	 * home since it manages automatic reloading when the gitconfig file was
	 * modified and avoids unnecessary reloads.
	 *
	 * @param parent
	 *            a config with values not found directly in the returned config
	 * @param fs
	 *            the file system abstraction which will be necessary to perform
	 *            certain file system operations.
	 * @return the git configuration found in the user home
	 */
	public abstract FileBasedConfig OpenUserConfig(Config parent, FS fs);

	/*
	 * Open the gitconfig configuration found in the system-wide "etc"
	 * directory. Use {@link #getSystemConfig()} to get the current system-wide
	 * git configuration since it manages automatic reloading when the gitconfig
	 * file was modified and avoids unnecessary reloads.
	 *
	 * @param parent
	 *            a config with values not found directly in the returned
	 *            config. Null is a reasonable value here.
	 * @param fs
	 *            the file system abstraction which will be necessary to perform
	 *            certain file system operations.
	 * @return the gitconfig configuration found in the system-wide "etc"
	 *         directory
	 */
	public abstract FileBasedConfig OpenSystemConfig(Config parent, FS fs);

	/*
	 * Open the jgit configuration located at $XDG_CONFIG_HOME/jgit/config. Use
	 * {@link #getJGitConfig()} to get the current jgit configuration in the
	 * user home since it manages automatic reloading when the jgit config file
	 * was modified and avoids unnecessary reloads.
	 *
	 * @param parent
	 *            a config with values not found directly in the returned config
	 * @param fs
	 *            the file system abstraction which will be necessary to perform
	 *            certain file system operations.
	 * @return the jgit configuration located at $XDG_CONFIG_HOME/jgit/config
	 * @since 5.5.2
	 */
	public abstract FileBasedConfig OpenJGitConfig(Config parent, FS fs);

	/*
	 * Get the git configuration found in the user home. The configuration will
	 * be reloaded automatically if the configuration file was modified. Also
	 * reloads the system config if the system config file was modified. If the
	 * configuration file wasn't modified returns the cached configuration.
	 *
	 * @return the git configuration found in the user home
	 * @throws ConfigInvalidException
	 *             if configuration is invalid
	 * @throws IOException
	 *             if something went wrong when reading files
	 * @since 5.1.9
	 */
	public virtual StoredConfig UserConfig {
		get {
			FileBasedConfig c = userConfig.Get();
			if (c == null) {
				userConfig.CompareAndSet(null, OpenUserConfig(SystemConfig, FS.DETECTED));
				c = userConfig.Get();
			}
			// on the very first call this will check a second time if the system
			// config is outdated
			UpdateAll(c);
			return c;
		}
	}

	/*
	 * Get the jgit configuration located at $XDG_CONFIG_HOME/jgit/config. The
	 * configuration will be reloaded automatically if the configuration file
	 * was modified. If the configuration file wasn't modified returns the
	 * cached configuration.
	 *
	 * @return the jgit configuration located at $XDG_CONFIG_HOME/jgit/config
	 * @throws ConfigInvalidException
	 *             if configuration is invalid
	 * @throws IOException
	 *             if something went wrong when reading files
	 * @since 5.5.2
	 */
	public virtual StoredConfig JGitConfig {
		get {
			FileBasedConfig c = jgitConfig.Get();
			if (c == null) {
				jgitConfig.CompareAndSet(null, OpenJGitConfig(null, FS.DETECTED));
				c = jgitConfig.Get();
			}
			UpdateAll(c);
			return c;
		}
	}

	/*
	 * Get the gitconfig configuration found in the system-wide "etc" directory.
	 * The configuration will be reloaded automatically if the configuration
	 * file was modified otherwise returns the cached system level config.
	 *
	 * @return the gitconfig configuration found in the system-wide "etc"
	 *         directory
	 * @throws ConfigInvalidException
	 *             if configuration is invalid
	 * @throws IOException
	 *             if something went wrong when reading files
	 * @since 5.1.9
	 */
	public virtual StoredConfig SystemConfig {
		get {
			FileBasedConfig c = systemConfig.Get();
			if (c == null) {
				systemConfig.CompareAndSet(null, OpenSystemConfig(JGitConfig, FS.DETECTED));
				c = systemConfig.Get();
			}
			UpdateAll(c);
			return c;
		}
	}

	/*
	 * Gets the directory denoted by environment variable XDG_CONFIG_HOME. If
	 * the variable is not set or empty, return a path for
	 * {@code $HOME/.config}.
	 *
	 * @param fileSystem
	 *            {@link FS} to get the user's home directory
	 * @return a {@link Path} denoting the directory, which may exist or not, or
	 *         {@code null} if the environment variable is not set and there is
	 *         no home directory, or the path is invalid.
	 * @since 6.7
	 */
	public virtual Path GetXdgConfigDirectory(FS fileSystem) {
		string configHomePath = Getenv(Constants.XDG_CONFIG_HOME);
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
			LOG.Error(JGitText.Get().logXDGConfigHomeInvalid, configHomePath, e);
		}
		return null;
	}

	/*
	 * Gets the directory denoted by environment variable XDG_CACHE_HOME. If
	 * the variable is not set or empty, return a path for
	 * {@code $HOME/.cache}.
	 *
	 * @param fileSystem
	 *            {@link FS} to get the user's home directory
	 * @return a {@link Path} denoting the directory, which may exist or not, or
	 *         {@code null} if the environment variable is not set and there is
	 *         no home directory, or the path is invalid.
	 * @since 7.3
	 */
	public virtual Path GetXdgCacheDirectory(FS fileSystem) {
		string cacheHomePath = Getenv(Constants.XDG_CACHE_HOME);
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
			LOG.Error(JGitText.Get().logXDGCacheHomeInvalid, cacheHomePath, e);
		}
		return null;
	}

	/*
	 * Update config and its parents if they seem modified
	 *
	 * @param config
	 *            configuration to reload if outdated
	 * @throws ConfigInvalidException
	 *             if configuration is invalid
	 * @throws IOException
	 *             if something went wrong when reading files
	 */
	private void UpdateAll(Config config) {
		if (config == null) {
			return;
		}
		UpdateAll(config.BaseConfig);
		if (config is FileBasedConfig) {
			FileBasedConfig cfg = (FileBasedConfig)config;
			if (cfg.IsOutdated) {
				LOG.Debug("loading config {}", cfg);
				//$NON-NLS-1$
				cfg.Load();
			}
		}
	}

	/*
	 * Get the current system time
	 *
	 * @return the current system time
	 *
	 * @deprecated Use {@link #now()}
	 */
	public abstract long CurrentTime { get; }

	/*
	 * Get the current system time
	 *
	 * @return the current system time
	 *
	 * @since 7.1
	 */
	public virtual Instant Now() {
		// Subclasses overriding getCurrentTime should keep working
		// TODO(ifrade): Once we remove getCurrentTime, use Instant.now()
		return Instant.OfEpochMilli(CurrentTime);
	}

	/*
	 * Get "now" as civil time, in the System timezone
	 *
	 * @return the current system time
	 *
	 * @since 7.1
	 */
	public virtual LocalDateTime CivilNow() {
		return LocalDateTime.OfInstant(Now(), TimeZoneId);
	}

	/*
	 * Get clock instance preferred by this system.
	 *
	 * @return clock instance preferred by this system.
	 * @since 4.6
	 */
	public virtual MonotonicClock Clock => new MonotonicSystemClock();

	/*
	 * Get the local time zone
	 *
	 * @param when
	 *            a system timestamp
	 * @return the local time zone
	 *
	 * @deprecated Use {@link #getTimeZoneAt(Instant)} instead.
	 */
	public abstract int GetTimezone(long when);

	/*
	 * Get the local time zone offset at "when" time
	 *
	 * @param when
	 *            a system timestamp
	 * @return the local time zone
	 * @since 7.1
	 */
	public virtual ZoneOffset GetTimeZoneAt(Instant when) {
		return TimeZoneId.GetRules().GetOffset(when);
	}

	/*
	 * Get system time zone, possibly mocked for testing
	 *
	 * @return system time zone, possibly mocked for testing
	 * @since 1.2
	 *
	 * @deprecated Use {@link #getTimeZoneId()}
	 */
	public virtual global::Sharpen.TimeZone TimeZone => global::Sharpen.TimeZone.GetDefault();

	/*
	 * Get system time zone, possibly mocked for testing
	 *
	 * @return system time zone, possibly mocked for testing
	 * @since 7.1
	 */
	public virtual ZoneId TimeZoneId => ZoneId.SystemDefault();

	/*
	 * Get the locale to use
	 *
	 * @return the locale to use
	 * @since 1.2
	 */
	public virtual global::Sharpen.Locale Locale => global::Sharpen.Locale.GetDefault();

	/*
	 * Retrieves the default {@link Charset} depending on the system locale.
	 *
	 * @return the {@link Charset}
	 * @since 6.0
	 * @see <a href="https://openjdk.java.net/jeps/400">JEP 400</a>
	 */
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
					LOG.Error(JGitText.Get().logInvalidDefaultCharset, encoding);
				}
				catch (UnsupportedCharsetException e) {
					LOG.Error(JGitText.Get().logInvalidDefaultCharset, encoding);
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

	/*
	 * Returns a simple date format instance as specified by the given pattern.
	 *
	 * @param pattern
	 *            the pattern as defined in
	 *            {@link java.text.SimpleDateFormat#SimpleDateFormat(String)}
	 * @return the simple date format
	 * @since 2.0
	 */
	public virtual SimpleDateFormat GetSimpleDateFormat(string pattern) {
		return new SimpleDateFormat(pattern);
	}

	/*
	 * Returns a simple date format instance as specified by the given pattern.
	 *
	 * @param pattern
	 *            the pattern as defined in
	 *            {@link java.text.SimpleDateFormat#SimpleDateFormat(String)}
	 * @param locale
	 *            locale to be used for the {@code SimpleDateFormat}
	 * @return the simple date format
	 * @since 3.2
	 */
	public virtual SimpleDateFormat GetSimpleDateFormat(string pattern, global::Sharpen.Locale locale) {
		return new SimpleDateFormat(pattern, locale);
	}

	/*
	 * Returns a date/time format instance for the given styles.
	 *
	 * @param dateStyle
	 *            the date style as specified in
	 *            {@link java.text.DateFormat#getDateTimeInstance(int, int)}
	 * @param timeStyle
	 *            the time style as specified in
	 *            {@link java.text.DateFormat#getDateTimeInstance(int, int)}
	 * @return the date format
	 * @since 2.0
	 */
	public virtual DateFormat GetDateTimeInstance(int dateStyle, int timeStyle) {
		return DateFormat.GetDateTimeInstance(dateStyle, timeStyle);
	}

	/*
	 * Whether we are running on Windows.
	 *
	 * @return true if we are running on Windows.
	 */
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

	/*
	 * Whether we are running on Mac OS X
	 *
	 * @return true if we are running on Mac OS X
	 */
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

	/*
	 * Whether we are running on Linux.
	 *
	 * @return true if we are running on Linux.
	 * @since 6.3
	 */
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

	/*
	 * Whether we are running on Android.
	 *
	 * @return true if we are running on Android.
	 * @since 7.7
	 */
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

	/*
	 * Whether performance trace is enabled
	 *
	 * @return whether performance trace is enabled
	 * @since 6.5
	 */
	public virtual bool IsPerformanceTraceEnabled => performanceTrace;

	private string OsName {
		get {
			return GetProperty("os.name");
			//$NON-NLS-1$
		}
	}

	/*
	 * Check tree path entry for validity.
	 * <p>
	 * Scans a multi-directory path string such as {@code "src/main.c"}.
	 *
	 * @param path path string to scan.
	 * @throws org.eclipse.jgit.errors.CorruptObjectException path is invalid.
	 * @since 3.6
	 */
	public virtual void CheckPath(string path) {
		platformChecker.CheckPath(path);
	}

	/*
	 * Check tree path entry for validity.
	 * <p>
	 * Scans a multi-directory path string such as {@code "src/main.c"}.
	 *
	 * @param path
	 *            path string to scan.
	 * @throws org.eclipse.jgit.errors.CorruptObjectException
	 *             path is invalid.
	 * @since 4.2
	 */
	public virtual void CheckPath(byte[] path) {
		platformChecker.CheckPath(path, 0, path.Length);
	}

	static SystemReader() {
		LOG = LoggerFactory.GetLogger(typeof(SystemReader));
		performanceTrace = InitPerformanceTrace();
		{
			SystemReader r = new SystemReader.Default();
			r.Init();
			DEFAULT = r;
		}
		INSTANCE = DEFAULT;
	}
}
