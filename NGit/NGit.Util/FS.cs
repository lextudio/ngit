/*
 * Copyright (C) 2008, 2020 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using CommandFailedException = NGit.Errors.CommandFailedException;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using FileSnapshot = NGit.Internal.Storage.File.FileSnapshot;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using LockFailedException = NGit.Errors.LockFailedException;
using Repository = NGit.Repository;
using ShutdownHook = NGit.Internal.Util.ShutdownHook;
using StoredConfig = NGit.StoredConfig;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/// <summary>Abstraction to support various file system operations not in Java.</summary>
public abstract class FS {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(FS));

	/// <summary>
	/// An empty array of entries, suitable as a return value for
	/// <see cref="FS.List"/>.
	/// </summary>
	[Sharpen.JavaName("NO_ENTRIES")] protected internal static readonly WorkingTreeIterator.Entry[] NoEntries = new WorkingTreeIterator.Entry[] {  };

	[Sharpen.JavaName("VERSION")] private static readonly Pattern Version = Pattern.Compile("\\s(\\d+)\\.(\\d+)\\.(\\d+)");

	//$NON-NLS-1$
	[Sharpen.JavaName("EMPTY_PATH")] private static readonly Pattern EmptyPath = Pattern.Compile("^[\\p{javaWhitespace}" + File.pathSeparator + "]*$");

	//$NON-NLS-1$ //$NON-NLS-2$
	private bool? supportSymlinks;

	/// <summary>
	/// This class creates FS instances. It will be overridden by a Java7 variant
	/// if such can be detected in <see cref="FS.FSFactory.Detect"/>.
	/// </summary>
	public class FSFactory {
		/// <summary>Constructor</summary>
		protected internal FSFactory() {
			// empty
		}

		/// <summary>Detect the file system</summary>
		/// <param name="cygwinUsed">whether cygwin is used</param>
		/// <returns>FS instance</returns>
		public virtual FS Detect(bool? cygwinUsed) {
			if (SystemReader.GetInstance().IsWindows) {
				if (cygwinUsed == null) {
					cygwinUsed = Boolean.ValueOf(FS_Win32_Cygwin.IsCygwin());
				}
				if (cygwinUsed.BooleanValue()) {
					return new FS_Win32_Cygwin();
				}
				return new FS_Win32();
			}
			return new FS_POSIX();
		}
	}

	/// <summary>
	/// Result of an executed process. The caller is responsible to close the
	/// contained <see cref="TemporaryBuffer"/>s
	/// </summary>
	public class ExecutionResult {
		internal TemporaryBuffer stdout;

		internal TemporaryBuffer stderr;

		internal int rc;

		/// <param name="stdout">stdout stream</param>
		/// <param name="stderr">stderr stream</param>
		/// <param name="rc">return code</param>
		public ExecutionResult(TemporaryBuffer stdout, TemporaryBuffer stderr, int rc) {
			this.stdout = stdout;
			this.stderr = stderr;
			this.rc = rc;
		}

		/// <summary>Get buffered standard output stream</summary>
		/// <value>buffered standard output stream</value>
		public virtual TemporaryBuffer Stdout => stdout;

		/// <summary>Get buffered standard error stream</summary>
		/// <value>buffered standard error stream</value>
		public virtual TemporaryBuffer Stderr => stderr;

		/// <summary>Get the return code of the process</summary>
		/// <value>the return code of the process</value>
		public virtual int Rc => rc;
	}

	/// <summary>Attributes of FileStores on this system</summary>
	public sealed class FileStoreAttributes {
		/// <summary>Marker to detect undefined values when reading from the config file.</summary>
		[Sharpen.JavaName("UNDEFINED_DURATION")] internal static readonly Duration UndefinedDuration;

		/// <summary>
		/// Fallback filesystem timestamp resolution. The worst case timestamp
		/// resolution on FAT filesystems is 2 seconds.
		/// </summary>
		/// <remarks>Must be at least 1 second.</remarks>
		[Sharpen.JavaName("FALLBACK_TIMESTAMP_RESOLUTION")] public static readonly Duration FallbackTimestampResolution;

		/// <summary>
		/// Fallback FileStore attributes used when we can't measure the
		/// filesystem timestamp resolution. The last modified time granularity
		/// of FAT filesystems is 2 seconds.
		/// </summary>
		[Sharpen.JavaName("FALLBACK_FILESTORE_ATTRIBUTES")] public static readonly FS.FileStoreAttributes FallbackFilestoreAttributes;

		[Sharpen.JavaName("ONE_MICROSECOND")] internal static readonly long OneMicrosecond;

		[Sharpen.JavaName("ONE_MILLISECOND")] internal static readonly long OneMillisecond;

		[Sharpen.JavaName("ONE_SECOND")] internal static readonly long OneSecond;

		/// <summary>
		/// Minimum file system timestamp resolution granularity to check, in
		/// nanoseconds. Should be a positive power of ten smaller than
		/// <c>ONE_SECOND</c>. Must be strictly greater than zero, i.e.,
		/// minimum value is 1 nanosecond.
		/// </summary>
		/// <remarks>Currently set to 1 microsecond, but could also be lower still.</remarks>
		[Sharpen.JavaName("MINIMUM_RESOLUTION_NANOS")] internal static readonly long MinimumResolutionNanos;

		[Sharpen.JavaName("JAVA_VERSION_PREFIX")] internal static readonly string JavaVersionPrefix;

		//$NON-NLS-1$
		[Sharpen.JavaName("FALLBACK_MIN_RACY_INTERVAL")] internal static readonly Duration FallbackMinRacyInterval;

		internal static readonly Map<FileStore, FS.FileStoreAttributes> attributeCache;

		internal static readonly SimpleLruCache<Path, FS.FileStoreAttributes> attrCacheByPath;

		internal static readonly AtomicBoolean background;

		internal static readonly Map<FileStore, Lock> locks;

		internal static readonly AtomicInteger threadNumber;

		/// <summary>
		/// Use a separate executor with at most one thread to synchronize
		/// writing to the config. We write asynchronously since the config
		/// itself might be on a different file system, which might otherwise
		/// lead to locking problems.
		/// </summary>
		/// <remarks>
		/// Writing the config must not use a daemon thread, otherwise we may
		/// leave an inconsistent state on disk when the JVM shuts down. Use a
		/// small keep-alive time to avoid delays on shut-down.
		/// </remarks>
		[Sharpen.JavaName("SAVE_RUNNER")] internal static readonly ExecutorService SaveRunner;

		internal static void ShutdownSafeRunner() {
			try {
				SaveRunner.ShutdownNow();
				SaveRunner.AwaitTermination(100, TimeUnit.MILLISECONDS);
			}
			catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
				// Ignore; we're shutting down
			}
		}

		/// <summary>Whether FileStore attributes should be determined asynchronously</summary>
		/// <param name="async">
		/// whether FileStore attributes should be determined
		///            asynchronously. If false access to cached attributes may
		///            block for some seconds for the first call per FileStore
		/// </param>
		public static void SetBackground(bool async) {
			background.Set(async);
		}

		/// <summary>
		/// Configures size and purge factor of the path-based cache for file
		/// system attributes. Caching of file system attributes avoids recurring
		/// lookup of @{code FileStore} of files which may be expensive on some
		/// platforms.
		/// </summary>
		/// <param name="maxSize">maximum size of the cache, default is 100</param>
		/// <param name="purgeFactor">
		/// when the size of the map reaches maxSize the oldest
		///            entries will be purged to free up some space for new
		///            entries, <c>purgeFactor</c> is the fraction of
		///            <c>maxSize</c> to purge when this happens
		/// </param>
		public static void ConfigureAttributesPathCache(int maxSize, float purgeFactor) {
			attrCacheByPath.Configure(maxSize, purgeFactor);
		}

		/// <summary>Get the FileStoreAttributes for the given FileStore</summary>
		/// <param name="path">file residing in the FileStore to get attributes for</param>
		/// <returns>FileStoreAttributes for the given path.</returns>
		public static FS.FileStoreAttributes Get(Path path) {
			try {
				path = path.ToAbsolutePath();
				Path dir = Files.IsDirectory(path) ? path : path.GetParent();
				if (dir == null) {
					return FallbackFilestoreAttributes;
				}
				FS.FileStoreAttributes cached = attrCacheByPath.Get(dir);
				if (cached != null) {
					return cached;
				}
				FS.FileStoreAttributes attrs = GetFileStoreAttributes(dir);
				if (attrs == null) {
					// Don't cache, result might be late
					return FallbackFilestoreAttributes;
				}
				attrCacheByPath.Put(dir, attrs);
				return attrs;
			}
			catch (System.Security.SecurityException e) {
				return FallbackFilestoreAttributes;
			}
		}

		internal static FS.FileStoreAttributes GetFileStoreAttributes(Path dir) {
			FileStore s;
			CompletableFuture<Optional<FS.FileStoreAttributes>> f = null;
			try {
				if (Files.Exists(dir)) {
					s = Files.GetFileStore(dir);
					FS.FileStoreAttributes c = attributeCache.Get(s);
					if (c != null) {
						return c;
					}
					if (!Files.IsWritable(dir)) {
						// cannot measure resolution in a read-only directory
						Log.Debug("{}: cannot measure timestamp resolution in read-only directory {}", Thread.CurrentThread(), dir);
						return FallbackFilestoreAttributes;
					}
				}
				else {
					// cannot determine FileStore of an unborn directory
					Log.Debug("{}: cannot measure timestamp resolution of unborn directory {}", Thread.CurrentThread(), dir);
					return FallbackFilestoreAttributes;
				}
				f = CompletableFuture.SupplyAsync<Optional<FS.FileStoreAttributes>>(new SupplierLambda<Optional<FS.FileStoreAttributes>>(() => {
					Lock @lock = locks.ComputeIfAbsent(s, new FunctionLambda<FileStore, Lock>((l) => new ReentrantLock()));
					if (!@lock.TryLock()) {
						Log.Debug("{}: couldn't get lock to measure timestamp resolution in {}", Thread.CurrentThread(), dir);
						return Optional.Empty<FS.FileStoreAttributes>();
					}
					Optional<FS.FileStoreAttributes> attributes = Optional.Empty<FS.FileStoreAttributes>();
					try {
						// Some earlier future might have set the value
						// and removed itself since we checked for the
						// value above. Hence check cache again.
						FS.FileStoreAttributes c = attributeCache.Get(s);
						if (c != null) {
							return Optional.Of<FS.FileStoreAttributes>(c);
						}
						attributes = ReadFromConfig(s);
						if (attributes.IsPresent()) {
							attributeCache.Put(s, attributes.Get());
							return attributes;
						}
						Optional<Duration> resolution = MeasureFsTimestampResolution(s, dir);
						if (resolution.IsPresent()) {
							c = new FS.FileStoreAttributes(resolution.Get());
							attributeCache.Put(s, c);
							// for high timestamp resolution measure
							// minimal racy interval
							if (c.fsTimestampResolution.ToNanos() < 100_000_000L) {
								c.minimalRacyInterval = MeasureMinimalRacyInterval(dir);
							}
							if (Log.IsDebugEnabled()) {
								Log.Debug(c.ToString());
							}
							FS.FileStoreAttributes newAttrs = c;
							SaveRunner.Execute(new RunnableLambda(() => SaveToConfig(s, newAttrs)));
						}
						attributes = Optional.Of<FS.FileStoreAttributes>(c);
					}
					finally {
						@lock.Unlock();
						locks.Remove(s);
					}
					return attributes;
				}));
				f = f.Exceptionally(new FunctionLambda<System.Exception, Optional<FS.FileStoreAttributes>>((e) => {
					Log.Error(e.Message, e);
					return Optional.Empty<FS.FileStoreAttributes>();
				}));
				// even if measuring in background wait a little - if the result
				// arrives, it's better than returning the large fallback
				bool runInBackground = background.Get();
				Optional<FS.FileStoreAttributes> d = runInBackground ? f.Get(100, TimeUnit.MILLISECONDS) : f.Get();
				if (d.IsPresent()) {
					return d.Get();
				}
				else if (runInBackground) {
					// return null until measurement is finished
					return null;
				}
				// fall through and return fallback
			}
			catch (System.IO.IOException e) {
				Cancel(f);
				Log.Error(e.Message, e);
			}
			catch (ExecutionException e) {
				Cancel(f);
				Log.Error(e.Message, e);
			}
			catch (CancellationException e) {
				Cancel(f);
				Log.Error(e.Message, e);
			}
			catch (TimeoutException e) {
				Cancel(f);
				// use fallback
			}
			catch (System.Security.SecurityException e) {
				Cancel(f);
				// use fallback
			}
			catch (System.Threading.ThreadInterruptedException e) {
				Cancel(f);
				Log.Error(e.Message, e);
				Thread.CurrentThread().Interrupt();
			}
			Log.Debug("{}: use fallback timestamp resolution for directory {}", Thread.CurrentThread(), dir);
			return FallbackFilestoreAttributes;
		}

		internal static void Cancel(CompletableFuture<Optional<FS.FileStoreAttributes>> f) {
			if (f != null) {
				f.Cancel(true);
			}
		}

		internal static Duration MeasureMinimalRacyInterval(Path dir) {
			Log.Debug("{}: start measure minimal racy interval in {}", Thread.CurrentThread(), dir);
			int n = 0;
			int failures = 0;
			long racyNanos = 0;
			ArrayList<long?> deltas = new ArrayList<long?>();
			Path probe = dir.Resolve(".probe-" + UUID.RandomUUID());
			//$NON-NLS-1$
			Instant end = Instant.Now().PlusSeconds(3);
			try {
				probe.ToFile().DeleteOnExit();
				Files.CreateFile(probe);
				do {
					n++;
					Write(probe, "a");
					//$NON-NLS-1$
					FileSnapshot snapshot = FileSnapshot.Save(probe.ToFile());
					Read(probe);
					Write(probe, "b");
					//$NON-NLS-1$
					if (!snapshot.IsModified(probe.ToFile())) {
						deltas.Add(Long.ValueOf(snapshot.LastDelta()));
						racyNanos = snapshot.LastRacyThreshold();
						failures++;
					}
				} while (Instant.Now().CompareTo(end) < 0);
			}
			catch (System.IO.IOException e) {
				Log.Error(e.Message, e);
				return FallbackMinRacyInterval;
			}
			finally {
				DeleteProbe(probe);
			}
			if (failures > 0) {
				Stats stats = new Stats();
				foreach (long? d in deltas) {
					stats.Add(d.Value);
				}
				Log.Debug("delta [ns] since modification FileSnapshot failed to detect\n" + "count, failures, racy limit [ns], delta min [ns]," + " delta max [ns], delta avg [ns]," + " delta stddev [ns]\n" + "{}, {}, {}, {}, {}, {}, {}", n, failures, racyNanos, stats.Min(), stats.Max(), stats.Avg(), stats.Stddev());
				return Duration.OfNanos(Double.ValueOf(stats.Max()).LongValue());
			}
			// since no failures occurred using the measured filesystem
			// timestamp resolution there is no need for minimal racy interval
			Log.Debug("{}: no failures when measuring minimal racy interval", Thread.CurrentThread());
			return Duration.ZERO;
		}

		internal static void Write(Path p, string body) {
			Path parent = p.GetParent();
			if (parent != null) {
				FileUtils.Mkdirs(parent.ToFile(), true);
			}
			using (Writer w = new OutputStreamWriter(Files.NewOutputStream(p), StandardCharsets.UTF_8))
			{
				w.Write(body);
			}
		}

		internal static string Read(Path p) {
			byte[] body = IO.ReadFully(p.ToFile());
			return Strings.New(body, 0, body.Length, StandardCharsets.UTF_8);
		}

		internal static Optional<Duration> MeasureFsTimestampResolution(FileStore s, Path dir) {
			if (Log.IsDebugEnabled()) {
				Log.Debug("{}: start measure timestamp resolution {} in {}", Thread.CurrentThread(), s, dir);
			}
			Path probe = dir.Resolve(".probe-" + UUID.RandomUUID());
			//$NON-NLS-1$
			try {
				probe.ToFile().DeleteOnExit();
				Files.CreateFile(probe);
				Duration fsResolution = GetFsResolution(s, dir, probe);
				Duration clockResolution = MeasureClockResolution();
				fsResolution = fsResolution.Plus(clockResolution);
				if (Log.IsDebugEnabled()) {
					Log.Debug("{}: end measure timestamp resolution {} in {}; got {}", Thread.CurrentThread(), s, dir, fsResolution);
				}
				return Optional.Of<Duration>(fsResolution);
			}
			catch (System.Security.SecurityException e) {
				// Log it here; most likely deleteProbe() below will also run
				// into a SecurityException, and then this one will be lost
				// without trace.
				Log.Warn(e.Message, e);
			}
			catch (AccessDeniedException e) {
				Log.Warn(e.Message, e);
				// see bug 548648
			}
			catch (System.IO.IOException e) {
				Log.Error(e.Message, e);
			}
			finally {
				DeleteProbe(probe);
			}
			return Optional.Empty<Duration>();
		}

		internal static Duration GetFsResolution(FileStore s, Path dir, Path probe) {
			File probeFile = probe.ToFile();
			FileTime t1 = Files.GetLastModifiedTime(probe);
			Instant t1i = t1.ToInstant();
			FileTime t2;
			Duration last = FallbackTimestampResolution;
			long minScale = MinimumResolutionNanos;
			long scale = OneSecond;
			long high = TimeUnit.MILLISECONDS.ToSeconds(last.ToMillis());
			long low = 0;
			// Try up-front at microsecond and millisecond
			long[] tries = new long[] { OneMicrosecond, OneMillisecond };
			foreach (long interval in tries) {
				if (interval >= OneMillisecond) {
					probeFile.SetLastModified(t1i.PlusNanos(interval).ToEpochMilli());
				}
				else {
					Files.SetLastModifiedTime(probe, FileTime.From(t1i.PlusNanos(interval)));
				}
				t2 = Files.GetLastModifiedTime(probe);
				if (t2.CompareTo(t1) > 0) {
					Duration diff = Duration.Between(t1i, t2.ToInstant());
					if (!diff.IsZero() && !diff.IsNegative() && diff.CompareTo(last) < 0) {
						scale = interval;
						high = 1;
						last = diff;
						break;
					}
				}
				else {
					// Makes no sense going below
					minScale = JavaMath.Max(minScale, interval);
				}
			}
			// Binary search loop
			while (high > low) {
				long mid = (high + low) / 2;
				if (mid == 0) {
					// Smaller than current scale. Adjust scale.
					long newScale = scale / 10;
					if (newScale < minScale) {
						break;
					}
					high *= scale / newScale;
					low *= scale / newScale;
					scale = newScale;
					mid = (high + low) / 2;
				}
				long delta = mid * scale;
				if (scale >= OneMillisecond) {
					probeFile.SetLastModified(t1i.PlusNanos(delta).ToEpochMilli());
				}
				else {
					Files.SetLastModifiedTime(probe, FileTime.From(t1i.PlusNanos(delta)));
				}
				t2 = Files.GetLastModifiedTime(probe);
				int cmp = t2.CompareTo(t1);
				if (cmp > 0) {
					high = mid;
					Duration diff = Duration.Between(t1i, t2.ToInstant());
					if (diff.IsZero() || diff.IsNegative()) {
						Log.Warn(JGitText.Get().logInconsistentFiletimeDiff, Thread.CurrentThread(), s, dir, t2, t1, diff, last);
						break;
					}
					else if (diff.CompareTo(last) > 0) {
						Log.Warn(JGitText.Get().logLargerFiletimeDiff, Thread.CurrentThread(), s, dir, diff, last);
						break;
					}
					last = diff;
				}
				else if (cmp < 0) {
					Log.Warn(JGitText.Get().logSmallerFiletime, Thread.CurrentThread(), s, dir, t2, t1, last);
					break;
				}
				else {
					// No discernible difference
					low = mid + 1;
				}
			}
			return last;
		}

		internal static Duration MeasureClockResolution() {
			Duration clockResolution = Duration.ZERO;
			for (int i = 0; i < 10; i++) {
				Instant t1 = Instant.Now();
				Instant t2 = t1;
				while (t2.CompareTo(t1) <= 0) {
					t2 = Instant.Now();
				}
				Duration r = Duration.Between(t1, t2);
				if (r.CompareTo(clockResolution) > 0) {
					clockResolution = r;
				}
			}
			return clockResolution;
		}

		internal static void DeleteProbe(Path probe) {
			try {
				FileUtils.Delete(probe.ToFile(), FileUtils.SkipMissing | FileUtils.Retry);
			}
			catch (System.IO.IOException e) {
				Log.Error(e.Message, e);
			}
		}

		internal static Optional<FS.FileStoreAttributes> ReadFromConfig(FileStore s) {
			StoredConfig userConfig;
			try {
				userConfig = SystemReader.GetInstance().UserConfig;
			}
			catch (System.IO.IOException e) {
				Log.Error(JGitText.Get().readFileStoreAttributesFailed, e);
				return Optional.Empty<FS.FileStoreAttributes>();
			}
			catch (ConfigInvalidException e) {
				Log.Error(JGitText.Get().readFileStoreAttributesFailed, e);
				return Optional.Empty<FS.FileStoreAttributes>();
			}
			string key = GetConfigKey(s);
			Duration resolution = Duration.OfNanos(userConfig.GetTimeUnit(ConfigConstants.ConfigFilesystemSection, key, ConfigConstants.ConfigKeyTimestampResolution, UndefinedDuration.ToNanos(), TimeUnit.NANOSECONDS));
			if (UndefinedDuration.Equals(resolution)) {
				return Optional.Empty<FS.FileStoreAttributes>();
			}
			Duration minRacyThreshold = Duration.OfNanos(userConfig.GetTimeUnit(ConfigConstants.ConfigFilesystemSection, key, ConfigConstants.ConfigKeyMinRacyThreshold, UndefinedDuration.ToNanos(), TimeUnit.NANOSECONDS));
			FS.FileStoreAttributes c = new FS.FileStoreAttributes(resolution);
			if (!UndefinedDuration.Equals(minRacyThreshold)) {
				c.minimalRacyInterval = minRacyThreshold;
			}
			return Optional.Of<FS.FileStoreAttributes>(c);
		}

		internal static void SaveToConfig(FileStore s, FS.FileStoreAttributes c) {
			StoredConfig jgitConfig;
			try {
				jgitConfig = SystemReader.GetInstance().JGitConfig;
			}
			catch (System.IO.IOException e) {
				Log.Error(JGitText.Get().saveFileStoreAttributesFailed, e);
				return;
			}
			catch (ConfigInvalidException e) {
				Log.Error(JGitText.Get().saveFileStoreAttributesFailed, e);
				return;
			}
			long resolution = c.FsTimestampResolution.ToNanos();
			TimeUnit resolutionUnit = GetUnit(resolution);
			long resolutionValue = resolutionUnit.Convert(resolution, TimeUnit.NANOSECONDS);
			long minRacyThreshold = c.MinimalRacyInterval.ToNanos();
			TimeUnit minRacyThresholdUnit = GetUnit(minRacyThreshold);
			long minRacyThresholdValue = minRacyThresholdUnit.Convert(minRacyThreshold, TimeUnit.NANOSECONDS);
			int max_retries = 5;
			int retries = 0;
			bool succeeded = false;
			string key = GetConfigKey(s);
			while (!succeeded && retries < max_retries) {
				try {
					jgitConfig.SetString(ConfigConstants.ConfigFilesystemSection, key, ConfigConstants.ConfigKeyTimestampResolution, Strings.Format("%d %s", Long.ValueOf(resolutionValue), resolutionUnit.Name().ToLowerCase()));
					jgitConfig.SetString(ConfigConstants.ConfigFilesystemSection, key, ConfigConstants.ConfigKeyMinRacyThreshold, Strings.Format("%d %s", Long.ValueOf(minRacyThresholdValue), minRacyThresholdUnit.Name().ToLowerCase()));
					jgitConfig.Save();
					succeeded = true;
				}
				catch (LockFailedException e) {
					// race with another thread, wait a bit and try again
					try {
						retries++;
						if (retries < max_retries) {
							Thread.Sleep(100);
							Log.Debug("locking {} failed, retries {}/{}", jgitConfig, Integer.ValueOf(retries), Integer.ValueOf(max_retries));
						}
						else {
							Log.Warn(MessageFormat.Format(JGitText.Get().lockFailedRetry, jgitConfig, Integer.ValueOf(retries)));
						}
					}
					catch (System.Threading.ThreadInterruptedException e1) {
						Thread.CurrentThread().Interrupt();
						break;
					}
				}
				catch (System.IO.IOException e) {
					Log.Error(MessageFormat.Format(JGitText.Get().cannotSaveConfig, jgitConfig), e);
					break;
				}
			}
		}

		internal static string GetConfigKey(FileStore s) {
			string storeKey;
			if (SystemReader.GetInstance().IsWindows) {
				object attribute = null;
				try {
					attribute = s.GetAttribute("volume:vsn");
					//$NON-NLS-1$
				}
				catch (System.IO.IOException ignored) {
					// ignore
				}
				if (attribute is int) {
					storeKey = attribute.ToString();
				}
				else {
					storeKey = s.Name();
				}
			}
			else {
				storeKey = s.Name();
			}
			return JavaVersionPrefix + storeKey;
		}

		internal static TimeUnit GetUnit(long nanos) {
			TimeUnit unit;
			if (nanos < 200_000L) {
				unit = TimeUnit.NANOSECONDS;
			}
			else if (nanos < 200_000_000L) {
				unit = TimeUnit.MICROSECONDS;
			}
			else {
				unit = TimeUnit.MILLISECONDS;
			}
			return unit;
		}

		internal readonly Duration fsTimestampResolution;

		internal Duration minimalRacyInterval;

		/// <summary>Get the minimal racy interval</summary>
		/// <value>
		/// the measured minimal interval after a file has been modified
		///         in which we cannot rely on lastModified to detect
		///         modifications
		/// </value>
		public Duration MinimalRacyInterval => minimalRacyInterval;

		/// <summary>Get the measured filesystem timestamp resolution</summary>
		/// <value>the measured filesystem timestamp resolution</value>
		public Duration FsTimestampResolution => fsTimestampResolution;

		/// <summary>
		/// Construct a FileStoreAttributeCache entry for the given filesystem
		/// timestamp resolution
		/// </summary>
		/// <param name="fsTimestampResolution">resolution of filesystem timestamps</param>
		public FileStoreAttributes(Duration fsTimestampResolution) {
			this.fsTimestampResolution = fsTimestampResolution;
			this.minimalRacyInterval = Duration.ZERO;
		}

		public override string ToString() {
			return Strings.Format("FileStoreAttributes[fsTimestampResolution=%,d \u00b5s, " + "minimalRacyInterval=%,d \u00b5s]", fsTimestampResolution.ToNanos() / 1000, minimalRacyInterval.ToNanos() / 1000);
		}

		static FileStoreAttributes() {
			UndefinedDuration = Duration.OfNanos(Long.MAX_VALUE);
			FallbackTimestampResolution = Duration.OfSeconds(2);
			FallbackFilestoreAttributes = new FS.FileStoreAttributes(FallbackTimestampResolution);
			OneMicrosecond = TimeUnit.MICROSECONDS.ToNanos(1);
			OneMillisecond = TimeUnit.MILLISECONDS.ToNanos(1);
			OneSecond = TimeUnit.SECONDS.ToNanos(1);
			MinimumResolutionNanos = OneMicrosecond;
			JavaVersionPrefix = JavaSystem.GetProperty("java.vendor") + '|' + JavaSystem.GetProperty("java.version") + '|';
			FallbackMinRacyInterval = Duration.OfMillis(10);
			attributeCache = new ConcurrentHashMap<FileStore, FS.FileStoreAttributes>();
			attrCacheByPath = new SimpleLruCache<Path, FS.FileStoreAttributes>(100, 0.2f);
			background = new AtomicBoolean();
			locks = new ConcurrentHashMap<FileStore, Lock>();
			threadNumber = new AtomicInteger(1);
			SaveRunner = new ThreadPoolExecutor(0, 1, 1L, TimeUnit.MILLISECONDS, new LinkedBlockingQueue<Runnable>(), new ThreadFactoryLambda((runnable) => {
				Thread t = new Thread(runnable, "JGit-FileStoreAttributeWriter-" + threadNumber.GetAndIncrement());
				// Make sure these threads do finish
				t.SetDaemon(false);
				return t;
			}));
			{
				// Shut down the SAVE_RUNNER on System.exit()
				ShutdownHook.Instance.Register(new ShutdownHook.ListenerLambda(() => ShutdownSafeRunner()));
			}
		}
	}

	/// <summary>The auto-detected implementation selected for this operating system and JRE.</summary>
	[Sharpen.JavaName("DETECTED")] public static readonly FS Detected = Detect();

	private static volatile FS.FSFactory factory;

	/// <summary>Auto-detect the appropriate file system abstraction.</summary>
	/// <returns>detected file system abstraction</returns>
	public static FS Detect() {
		return Detect(null);
	}

	/// <summary>
	/// Auto-detect the appropriate file system abstraction, taking into account
	/// the presence of a Cygwin installation on the system. Using jgit in
	/// combination with Cygwin requires a more elaborate (and possibly slower)
	/// resolution of file system paths.
	/// </summary>
	/// <param name="cygwinUsed">
	/// <list type="bullet">
	///            <item><description><c>Boolean.TRUE</c> to assume that Cygwin is used in
	///            combination with jgit</description></item>
	///            <item><description><c>Boolean.FALSE</c> to assume that Cygwin is
	///            not used with jgit</description></item>
	///            <item><description><c>null</c> to auto-detect whether a Cygwin
	///            installation is present on the system and in this case assume
	///            that Cygwin is used</description></item>
	///            </list>
	///
	///            Note: this parameter is only relevant on Windows.
	/// </param>
	/// <returns>detected file system abstraction</returns>
	public static FS Detect(bool? cygwinUsed) {
		if (factory == null) {
			factory = new FS.FSFactory();
		}
		return factory.Detect(cygwinUsed);
	}

	/// <summary>
	/// Get cached FileStore attributes, if not yet available measure them using
	/// a probe file under the given directory.
	/// </summary>
	/// <param name="dir">
	/// the directory under which the probe file will be created to
	///            measure the timer resolution.
	/// </param>
	/// <returns>measured filesystem timestamp resolution</returns>
	public static FS.FileStoreAttributes GetFileStoreAttributes(Path dir) {
		return FS.FileStoreAttributes.Get(dir);
	}

	private volatile FS.Holder<File> userHome;

	private volatile FS.Holder<File> gitSystemConfig;

	/// <summary>Constructs a file system abstraction.</summary>
	protected internal FS() {
		// Do nothing by default.
	}

	/// <summary>Initialize this FS using another's current settings.</summary>
	/// <param name="src">the source FS to copy from.</param>
	protected internal FS(FS src) {
		userHome = src.userHome;
		gitSystemConfig = src.gitSystemConfig;
	}

	/// <summary>Create a new instance of the same type of FS.</summary>
	/// <returns>a new instance of the same type of FS.</returns>
	public abstract FS NewInstance();

	/// <summary>Does this operating system and JRE support the execute flag on files?</summary>
	/// <returns>
	/// true if this implementation can provide reasonably accurate
	///         executable bit information; false otherwise.
	/// </returns>
	public abstract bool SupportsExecute();

	/// <summary>
	/// Does this file system support atomic file creation via
	/// java.io.File#createNewFile()? In certain environments (e.g. on NFS) it is
	/// not guaranteed that when two file system clients run createNewFile() in
	/// parallel only one will succeed. In such cases both clients may think they
	/// created a new file.
	/// </summary>
	/// <returns>
	/// true if this implementation support atomic creation of new Files
	///         by <c>java.io.File.createNewFile()</c>
	/// </returns>
	public virtual bool SupportsAtomicCreateNewFile() {
		return true;
	}

	/// <summary>
	/// Does this operating system and JRE supports symbolic links. The
	/// capability to handle symbolic links is detected at runtime.
	/// </summary>
	/// <returns>true if symbolic links may be used</returns>
	public virtual bool SupportsSymlinks() {
		if (supportSymlinks == null) {
			DetectSymlinkSupport();
		}
		return Boolean.TRUE.Equals(supportSymlinks);
	}

	private void DetectSymlinkSupport() {
		File tempFile = null;
		try {
			tempFile = File.CreateTempFile("tempsymlinktarget", "");
			//$NON-NLS-1$ //$NON-NLS-2$
			File linkName = new File(tempFile.GetPath() + "-tempsymlink");
			//$NON-NLS-1$
			CreateSymLink(linkName, tempFile.GetPath());
			supportSymlinks = Boolean.TRUE;
			linkName.Delete();
		}
		catch (System.IO.IOException e) {
			supportSymlinks = Boolean.FALSE;
		}
		catch (System.NotSupportedException e) {
			supportSymlinks = Boolean.FALSE;
		}
		catch (System.Security.SecurityException e) {
			supportSymlinks = Boolean.FALSE;
		}
		catch (InternalError e) {
			supportSymlinks = Boolean.FALSE;
		}
		finally {
			if (tempFile != null) {
				try {
					FileUtils.Delete(tempFile);
				}
				catch (System.IO.IOException e) {
					Log.Error(JGitText.Get().cannotDeleteFile, tempFile);
				}
			}
		}
	}

	/// <summary>Is this file system case sensitive</summary>
	/// <value>true if this implementation is case sensitive</value>
	public abstract bool IsCaseSensitive { get; }

	/// <summary>Determine if the file is executable (or not).</summary>
	/// <param name="f">abstract path to test.</param>
	/// <returns>true if the file is believed to be executable by the user.</returns>
	/// <remarks>
	/// <para>
	/// Not all platforms and JREs support executable flags on files. If the
	/// feature is unsupported this method will always return false.
	/// </para><para>
	/// If the platform supports symbolic links and <c>f</c> is a symbolic link
	/// this method returns false, rather than the state of the executable flags
	/// on the target file.</para>
	/// </remarks>
	public abstract bool CanExecute(File f);

	/// <summary>Set a file to be executable by the user.</summary>
	/// <param name="f">path to modify the executable status of.</param>
	/// <param name="canExec">true to enable execution; false to disable it.</param>
	/// <returns>true if the change succeeded; false otherwise.</returns>
	/// <remarks>
	/// Not all platforms and JREs support executable flags on files. If the
	/// feature is unsupported this method will always return false and no
	/// changes will be made to the file specified.
	/// </remarks>
	public abstract bool SetExecute(File f, bool canExec);

	/// <summary>
	/// Get the last modified time of a file system object. If the OS/JRE support
	/// symbolic links, the modification time of the link is returned, rather
	/// than that of the link target.
	/// </summary>
	/// <param name="p">a <c>Path</c> object.</param>
	/// <returns>last modified time of p</returns>
	public virtual Instant LastModifiedInstant(Path p) {
		return FileUtils.LastModifiedInstant(p);
	}

	/// <summary>
	/// Get the last modified time of a file system object. If the OS/JRE support
	/// symbolic links, the modification time of the link is returned, rather
	/// than that of the link target.
	/// </summary>
	/// <param name="f">a <c>File</c> object.</param>
	/// <returns>last modified time of p</returns>
	public virtual Instant LastModifiedInstant(File f) {
		return FileUtils.LastModifiedInstant(f.ToPath());
	}

	/// <summary>Set the last modified time of a file system object.</summary>
	/// <param name="p">a <c>Path</c> object.</param>
	/// <param name="time">last modified time</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>For symlinks it sets the modified time of the link target.</remarks>
	public virtual void SetLastModified(Path p, Instant time) {
		FileUtils.SetLastModified(p, time);
	}

	/// <summary>
	/// Get the length of a file or link, If the OS/JRE supports symbolic links
	/// it's the length of the link, else the length of the target.
	/// </summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <returns>length of a file</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual long Length(File path) {
		return FileUtils.GetLength(path);
	}

	/// <summary>Delete a file. Throws an exception if delete fails.</summary>
	/// <param name="f">a <c>java.io.File</c> object.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Delete(File f) {
		FileUtils.Delete(f);
	}

	/// <summary>Resolve this file to its actual path name that the JRE can use.</summary>
	/// <param name="dir">directory relative to which the path name is.</param>
	/// <param name="name">path name to translate.</param>
	/// <returns>
	/// the translated path. <c>new File(dir,name)</c> if this
	///         platform does not require path name translation.
	/// </returns>
	/// <remarks>
	/// <para>
	/// This method can be relatively expensive. Computing a translation may
	/// require forking an external process per path name translated. Callers
	/// should try to minimize the number of translations necessary by caching
	/// the results.
	/// </para><para>
	/// Not all platforms and JREs require path name translation. Currently only
	/// Cygwin on Win32 require translation for Cygwin based paths.</para>
	/// </remarks>
	public virtual File Resolve(File dir, string name) {
		File abspn = new File(name);
		if (abspn.IsAbsolute()) {
			return abspn;
		}
		return new File(dir, name);
	}

	/// <summary>Determine the user's home directory (location where preferences are).</summary>
	/// <returns>the user's home directory; null if the user does not have one.</returns>
	/// <remarks>
	/// <para>
	/// This method can be expensive on the first invocation if path name
	/// translation is required. Subsequent invocations return a cached result.
	/// </para><para>
	/// Not all platforms and JREs require path name translation. Currently only
	/// Cygwin on Win32 requires translation of the Cygwin HOME directory.</para>
	/// </remarks>
	public virtual File UserHome() {
		FS.Holder<File> p = userHome;
		if (p == null) {
			p = new FS.Holder<File>(SafeUserHomeImpl());
			userHome = p;
		}
		return p.value;
	}

	private File SafeUserHomeImpl() {
		File home;
		try {
			home = UserHomeImpl();
			if (home != null) {
				home.ToPath();
				return home;
			}
		}
		catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
			Log.Error(JGitText.Get().exceptionWhileFindingUserHome, e);
		}
		home = DefaultUserHomeImpl();
		if (home != null) {
			try {
				home.ToPath();
				return home;
			}
			catch (InvalidPathException e) {
				Log.Error(MessageFormat.Format(JGitText.Get().invalidHomeDirectory, home), e);
			}
		}
		return null;
	}

	/// <summary>Set the user's home directory location.</summary>
	/// <param name="path">
	/// the location of the user's preferences; null if there is no
	///            home directory for the current user.
	/// </param>
	/// <returns><c>this</c>.</returns>
	public virtual FS SetUserHome(File path) {
		userHome = new FS.Holder<File>(path);
		return this;
	}

	/// <summary>Does this file system have problems with atomic renames?</summary>
	/// <returns>true if the caller should retry a failed rename of a lock file.</returns>
	public abstract bool RetryFailedLockFileCommit();

	/// <summary>Return all the attributes of a file, without following symbolic links.</summary>
	/// <param name="file">the file</param>
	/// <returns><c>BasicFileAttributes</c> of the file</returns>
	/// <exception cref="System.IO.IOException">in case of any I/O errors accessing the file</exception>
	public virtual BasicFileAttributes FileAttributes(File file) {
		return FileUtils.FileAttributes(file);
	}

	/// <summary>Determine the user's home directory (location where preferences are).</summary>
	/// <returns>the user's home directory; null if the user does not have one.</returns>
	protected internal virtual File UserHomeImpl() {
		return DefaultUserHomeImpl();
	}

	private File DefaultUserHomeImpl() {
		string home = SystemReader.GetInstance().GetProperty("user.home");
		//$NON-NLS-1$
		if (StringUtils.IsEmptyOrNull(home)) {
			return null;
		}
		return (new File(home)).GetAbsoluteFile();
	}

	/// <summary>
	/// Searches the given path to see if it contains one of the given files.
	/// Returns the first it finds which is executable. Returns null if not found
	/// or if path is null.
	/// </summary>
	/// <param name="path">List of paths to search separated by File.pathSeparator</param>
	/// <param name="lookFor">Files to search for in the given path</param>
	/// <returns>the first match found, or null</returns>
	protected internal static File SearchPath(string path, params string[] lookFor) {
		if (StringUtils.IsEmptyOrNull(path) || EmptyPath.Matcher(Strings.Chars(path)).Find()) {
			return null;
		}
		foreach (string p in path.SplitRegex(File.pathSeparator)) {
			foreach (string command in lookFor) {
				File file = new File(p, command);
				try {
					if (file.IsFile() && file.CanExecute()) {
						return file.GetAbsoluteFile();
					}
				}
				catch (System.Security.SecurityException e) {
					Log.Warn(MessageFormat.Format(JGitText.Get().skipNotAccessiblePath, file.GetPath()));
				}
			}
		}
		return null;
	}

	/// <summary>Execute a command and return a single line of output as a String</summary>
	/// <param name="dir">Working directory for the command</param>
	/// <param name="command">as component array</param>
	/// <param name="encoding">to be used to parse the command's output</param>
	/// <returns>
	/// the one-line output of the command or <c>null</c> if there is
	///         none
	/// </returns>
	/// <exception cref="CommandFailedException">thrown when the command failed (return code was non-zero)</exception>
	protected internal static string ReadPipe(File dir, string[] command, string encoding) {
		return ReadPipe(dir, command, encoding, null);
	}

	/// <summary>Execute a command and return a single line of output as a String</summary>
	/// <param name="dir">Working directory for the command</param>
	/// <param name="command">as component array</param>
	/// <param name="encoding">to be used to parse the command's output</param>
	/// <param name="env">
	/// Map of environment variables to be merged with those of the
	///            current process
	/// </param>
	/// <returns>
	/// the one-line output of the command or <c>null</c> if there is
	///         none
	/// </returns>
	/// <exception cref="CommandFailedException">thrown when the command failed (return code was non-zero)</exception>
	protected internal static string ReadPipe(File dir, string[] command, string encoding, Map<string, string> env) {
		bool debug = Log.IsDebugEnabled();
		try {
			if (debug) {
				Log.Debug("readpipe {},{}", Arrays.AsList<string>(command), dir);
				//$NON-NLS-1$
			}
			ProcessBuilder pb = new ProcessBuilder(command);
			pb.Directory(dir);
			if (env != null) {
				pb.Environment().PutAll(env);
			}
			Process p;
			try {
				p = pb.Start();
			}
			catch (System.IO.IOException e) {
				// Process failed to start
				throw new CommandFailedException(-1, e.Message, e);
			}
			p.GetOutputStream().Close();
			FS.GobblerThread gobbler = new FS.GobblerThread(p, command, dir);
			gobbler.Start();
			string r = null;
			Charset charset;
			try {
				charset = Charset.ForName(encoding);
			}
			catch (System.ArgumentException e) {
				throw new System.IO.IOException("Unsupported charset: " + encoding, e);
				//$NON-NLS-1$
			}
			using (BufferedReader lineRead = new BufferedReader(new InputStreamReader(p.GetInputStream(), charset)))
			{
				r = lineRead.ReadLine();
				if (debug) {
					Log.Debug("readpipe may return '{}'", StringUtils.EscapeControls(r));
					Log.Debug("remaining output:\n");
					//$NON-NLS-1$
					string l;
					while ((l = lineRead.ReadLine()) != null) {
						Log.Debug("{}", StringUtils.EscapeControls(l));
						//$NON-NLS-1$
					}
				}
			}
			for (; ; ) {
				try {
					int rc = p.WaitFor();
					gobbler.Join();
					if (rc == 0 && !gobbler.fail.Get()) {
						return r;
					}
					if (debug) {
						Log.Debug("readpipe rc=" + rc);
						//$NON-NLS-1$
					}
					throw new CommandFailedException(rc, gobbler.errorMessage.Get(), gobbler.exception.Get());
				}
				catch (System.Threading.ThreadInterruptedException ie) {
					// Stop bothering me, I have a zombie to reap.
				}
			}
		}
		catch (System.IO.IOException e) {
			Log.Error("Caught exception in FS.readPipe()", e);
			//$NON-NLS-1$
		}
		if (debug) {
			Log.Debug("readpipe returns null");
			//$NON-NLS-1$
		}
		return null;
	}

	internal class GobblerThread : Thread {
		/* The process has 5 seconds to exit after closing stderr */
		[Sharpen.JavaName("PROCESS_EXIT_TIMEOUT")] internal const int ProcessExitTimeout = 5;

		internal readonly Process p;

		internal readonly string desc;

		internal readonly string dir;

		internal readonly AtomicBoolean fail = new AtomicBoolean();

		internal readonly AtomicReference<string> errorMessage = new AtomicReference<string>();

		internal readonly AtomicReference<System.Exception> exception = new AtomicReference<System.Exception>();

		internal GobblerThread(Process p, string[] command, File dir) {
			this.p = p;
			this.desc = Arrays.ToString(command);
			this.dir = Objects.ToString(dir);
		}

		public override void Run() {
			StringBuilder err = new StringBuilder();
			try {
				using (InputStream @is = p.GetErrorStream())
				{
					int ch;
					while ((ch = @is.Read()) != -1) {
						err.Append((char)ch);
					}
				}
			}
			catch (System.IO.IOException e) {
				if (WaitForProcessCompletion(e) && p.ExitValue() != 0) {
					SetError(e, e.Message, p.ExitValue());
					fail.Set(true);
				}
				else {
					// ignore. command terminated faster and stream was just closed
					// or the process didn't terminate within timeout
				}
			}
			finally {
				if (WaitForProcessCompletion(null) && err.Length() > 0) {
					SetError(null, err.ToString(), p.ExitValue());
					if (p.ExitValue() != 0) {
						fail.Set(true);
					}
				}
			}
		}

		internal bool WaitForProcessCompletion(System.IO.IOException originalError) {
			try {
				if (!p.WaitFor(ProcessExitTimeout, TimeUnit.SECONDS)) {
					SetError(originalError, MessageFormat.Format(JGitText.Get().commandClosedStderrButDidntExit, desc, ProcessExitTimeout), -1);
					fail.Set(true);
					return false;
				}
			}
			catch (System.Threading.ThreadInterruptedException e) {
				SetError(originalError, MessageFormat.Format(JGitText.Get().threadInterruptedWhileRunning, desc), -1);
				fail.Set(true);
				return false;
			}
			return true;
		}

		internal void SetError(System.IO.IOException e, string message, int exitCode) {
			exception.Set(e);
			errorMessage.Set(MessageFormat.Format(JGitText.Get().exceptionCaughtDuringExecutionOfCommand, desc, dir, Integer.ValueOf(exitCode), message));
		}
	}

	/// <summary>Discover the path to the Git executable.</summary>
	/// <returns>
	/// the path to the Git executable or <c>null</c> if it cannot be
	///         determined.
	/// </returns>
	protected internal abstract File DiscoverGitExe();

	/// <summary>Discover the path to the system-wide Git configuration file</summary>
	/// <returns>
	/// the path to the system-wide Git configuration file or
	///         <c>null</c> if it cannot be determined.
	/// </returns>
	protected internal virtual File DiscoverGitSystemConfig() {
		File gitExe = DiscoverGitExe();
		if (gitExe == null) {
			return null;
		}
		// Bug 480782: Check if the discovered git executable is JGit CLI
		string v;
		try {
			v = ReadPipe(gitExe.GetParentFile(), new string[] { gitExe.GetPath(), "--version" }, SystemReader.GetInstance().DefaultCharset.Name());
		}
		catch (CommandFailedException e) {
			Log.Warn(e.Message);
			return null;
		}
		if (StringUtils.IsEmptyOrNull(v) || (v != null && v.StartsWithOrdinal("jgit"))) {
			//$NON-NLS-1$
			return null;
		}
		if (ParseVersion(v) < MakeVersion(2, 8, 0)) {
			// --show-origin was introduced in git 2.8.0. For older git: trick
			// it into printing the path to the config file by using "echo" as
			// the editor.
			Map<string, string> env = new HashMap<string, string>();
			env.Put("GIT_EDITOR", "echo");
			//$NON-NLS-1$ //$NON-NLS-2$
			string w;
			try {
				// This command prints the path even if it doesn't exist
				w = ReadPipe(gitExe.GetParentFile(), new string[] { gitExe.GetPath(), "config", "--system", "--edit" }, SystemReader.GetInstance().DefaultCharset.Name(), env);
			}
			catch (CommandFailedException e) {
				Log.Warn(e.Message);
				return null;
			}
			if (StringUtils.IsEmptyOrNull(w)) {
				return null;
			}
			return new File(w);
		}
		string w_1;
		try {
			w_1 = ReadPipe(gitExe.GetParentFile(), new string[] { gitExe.GetPath(), "config", "--system", "--show-origin", "--list", "-z" }, SystemReader.GetInstance().DefaultCharset.Name());
		}
		catch (CommandFailedException e) {
			// This command fails if the system config doesn't exist
			if (Log.IsDebugEnabled()) {
				Log.Debug(e.Message);
			}
			return null;
		}
		if (w_1 == null) {
			return null;
		}
		// We get NUL-terminated items; the first one will be a file name,
		// prefixed by "file:". (Using -z is crucial, otherwise git quotes file
		// names with special characters.)
		int nul = w_1.IndexOfOrdinal(0);
		if (nul <= 0) {
			return null;
		}
		w_1 = w_1.SubstringTo(0, nul);
		int colon = w_1.IndexOfOrdinal(':');
		if (colon < 0) {
			return null;
		}
		w_1 = w_1.Substring(colon + 1);
		return w_1.IsEmpty() ? null : new File(w_1);
	}

	private long ParseVersion(string version) {
		Matcher m = Version.Matcher(Strings.Chars(version));
		if (m.Find()) {
			try {
				return MakeVersion(Integer.ParseInt(m.Group(1)), Integer.ParseInt(m.Group(2)), Integer.ParseInt(m.Group(3)));
			}
			catch (NumberFormatException e) {
				// Ignore
			}
		}
		return -1;
	}

	private long MakeVersion(int major, int minor, int patch) {
		return ((major * 10_000L) + minor) * 10_000L + patch;
	}

	/// <summary>Get the currently used path to the system-wide Git configuration file.</summary>
	/// <value>
	/// the currently used path to the system-wide Git configuration file
	///         or <c>null</c> if none has been set.
	/// </value>
	public virtual File GitSystemConfig {
		get {
			if (gitSystemConfig == null) {
				gitSystemConfig = new FS.Holder<File>(DiscoverGitSystemConfig());
			}
			return gitSystemConfig.value;
		}
	}

	/// <summary>Set the path to the system-wide Git configuration file to use.</summary>
	/// <param name="configFile">the path to the config file.</param>
	/// <returns><c>this</c></returns>
	public virtual FS SetGitSystemConfig(File configFile) {
		gitSystemConfig = new FS.Holder<File>(configFile);
		return this;
	}

	/// <summary>Get the parent directory of this file's parent directory</summary>
	/// <param name="grandchild">a <c>java.io.File</c> object.</param>
	/// <returns>
	/// the parent directory of this file's parent directory or
	///         <c>null</c> in case there's no grandparent directory
	/// </returns>
	protected internal static File ResolveGrandparentFile(File grandchild) {
		if (grandchild != null) {
			File parent = grandchild.GetParentFile();
			if (parent != null) {
				return parent.GetParentFile();
			}
		}
		return null;
	}

	/// <summary>Check if a file is a symbolic link and read it</summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <returns>target of link or null</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string ReadSymLink(File path) {
		return FileUtils.ReadSymLink(path);
	}

	/// <summary>Whether the path is a symbolic link (and we support these).</summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <returns>true if the path is a symbolic link (and we support these)</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual bool IsSymLink(File path) {
		return FileUtils.IsSymlink(path);
	}

	/// <summary>
	/// Tests if the path exists, in case of a symbolic link, true even if the
	/// target does not exist
	/// </summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <returns>true if path exists</returns>
	public virtual bool Exists(File path) {
		return FileUtils.Exists(path);
	}

	/// <summary>
	/// Check if path is a directory. If the OS/JRE supports symbolic links and
	/// path is a symbolic link to a directory, this method returns false.
	/// </summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <returns>true if file is a directory,</returns>
	public virtual bool IsDirectory(File path) {
		return FileUtils.IsDirectory(path);
	}

	/// <summary>
	/// Examine if path represents a regular file. If the OS/JRE supports
	/// symbolic links the test returns false if path represents a symbolic link.
	/// </summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <returns>true if path represents a regular file</returns>
	public virtual bool IsFile(File path) {
		return FileUtils.IsFile(path);
	}

	/// <summary>
	/// Whether path is hidden, either starts with . on unix or has the hidden
	/// attribute in windows
	/// </summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <returns>
	/// true if path is hidden, either starts with . on unix or has the
	///         hidden attribute in windows
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual bool IsHidden(File path) {
		return FileUtils.IsHidden(path);
	}

	/// <summary>Set the hidden attribute for file whose name starts with a period.</summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <param name="hidden">whether to set the file hidden</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void SetHidden(File path, bool hidden) {
		FileUtils.SetHidden(path, hidden);
	}

	/// <summary>Create a symbolic link</summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <param name="target">target path of the symlink</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void CreateSymLink(File path, string target) {
		FileUtils.CreateSymLink(path, target);
	}

	/// <summary>
	/// A token representing a file created by
	/// <see cref="FS.CreateNewFileAtomic"/>. The token must be retained until the
	/// file has been deleted in order to guarantee that the unique file was
	/// created atomically. As soon as the file is no longer needed the lock
	/// token must be closed.
	/// </summary>
	public class LockToken : Closeable {
		internal bool isCreated;

		internal Optional<Path> link;

		internal LockToken(bool isCreated, Optional<Path> link) {
			this.isCreated = isCreated;
			this.link = link;
		}

		/// <summary>Whether the file was created successfully</summary>
		/// <value><c>true</c> if the file was created successfully</value>
		public virtual bool IsCreated => isCreated;

		public virtual void Close() {
			if (!link.IsPresent()) {
				return;
			}
			Path p = link.Get();
			if (!Files.Exists(p)) {
				return;
			}
			try {
				Files.Delete(p);
			}
			catch (System.IO.IOException e) {
				Log.Error(MessageFormat.Format(JGitText.Get().closeLockTokenFailed, this), e);
			}
		}

		public override string ToString() {
			return "LockToken [lockCreated=" + Strings.Of(isCreated) + ", link=" + (link.IsPresent() ? link.Get().GetFileName() + "]" : "<null>]");
			//$NON-NLS-1$
		}
	}

	/// <summary>
	/// Create a new file. See <c>java.io.File.createNewFile()</c>. Subclasses
	/// of this class may take care to provide a safe implementation for this
	/// even if <see cref="FS.SupportsAtomicCreateNewFile"/> is <c>false</c>
	/// </summary>
	/// <param name="path">the file to be created</param>
	/// <returns>
	/// LockToken this token must be closed after the created file was
	///         deleted
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual FS.LockToken CreateNewFileAtomic(File path) {
		return new FS.LockToken(path.CreateNewFile(), Optional.Empty<Path>());
	}

	/// <summary>
	/// See
	/// <see cref="FileUtils.RelativizePath"/>.
	/// </summary>
	/// <param name="base">
	/// The path against which <c>other</c> should be
	///            relativized.
	/// </param>
	/// <param name="other">The path that will be made relative to <c>base</c>.</param>
	/// <returns>
	/// A relative path that, when resolved against <c>base</c>,
	///         will yield the original <c>other</c>.
	/// </returns>
	/// <seealso cref="FileUtils.RelativizePath"/>
	public virtual string Relativize(string @base, string other) {
		return FileUtils.RelativizePath(@base, other, File.separator, this.IsCaseSensitive);
	}

	/// <summary>Enumerates children of a directory.</summary>
	/// <param name="directory">to get the children of</param>
	/// <param name="fileModeStrategy">to use to calculate the git mode of a child</param>
	/// <returns>an array of entries for the children</returns>
	public virtual WorkingTreeIterator.Entry[] List(File directory, FileTreeIterator.IFileModeStrategy fileModeStrategy) {
		File[] all = directory.ListFiles();
		if (all == null) {
			return NoEntries;
		}
		WorkingTreeIterator.Entry[] result = new WorkingTreeIterator.Entry[all.Length];
		for (int i = 0; i < result.Length; i++) {
			result[i] = new FileTreeIterator.FileEntry(all[i], this, fileModeStrategy);
		}
		return result;
	}

	/// <summary>
	/// Checks whether the given hook is defined for the given repository, then
	/// runs it with the given arguments.
	/// </summary>
	/// <param name="repository">The repository for which a hook should be run.</param>
	/// <param name="hookName">The name of the hook to be executed.</param>
	/// <param name="args">
	/// Arguments to pass to this hook. Cannot be <c>null</c>,
	///            but can be an empty array.
	/// </param>
	/// <returns>The ProcessResult describing this hook's execution.</returns>
	/// <exception cref="JGitInternalException">
	/// if we fail to run the hook somehow. Causes may include an
	///             interrupted process or I/O errors.
	/// </exception>
	/// <remarks>
	/// The hook's standard output and error streams will be redirected to
	/// <c>System.out</c> and <c>System.err</c> respectively. The
	/// hook will have no stdin.
	/// </remarks>
	public virtual ProcessResult RunHookIfPresent(Repository repository, string hookName, string[] args) {
		return RunHookIfPresent(repository, hookName, args, JavaSystem.@out, JavaSystem.err, null);
	}

	/// <summary>
	/// Checks whether the given hook is defined for the given repository, then
	/// runs it with the given arguments.
	/// </summary>
	/// <param name="repository">The repository for which a hook should be run.</param>
	/// <param name="hookName">The name of the hook to be executed.</param>
	/// <param name="args">
	/// Arguments to pass to this hook. Cannot be <c>null</c>,
	///            but can be an empty array.
	/// </param>
	/// <param name="outRedirect">
	/// A print stream on which to redirect the hook's stdout. Can be
	///            <c>null</c>, in which case the hook's standard output
	///            will be lost.
	/// </param>
	/// <param name="errRedirect">
	/// A print stream on which to redirect the hook's stderr. Can be
	///            <c>null</c>, in which case the hook's standard error
	///            will be lost.
	/// </param>
	/// <param name="stdinArgs">
	/// A string to pass on to the standard input of the hook. May be
	///            <c>null</c>.
	/// </param>
	/// <returns>The ProcessResult describing this hook's execution.</returns>
	/// <exception cref="JGitInternalException">
	/// if we fail to run the hook somehow. Causes may include an
	///             interrupted process or I/O errors.
	/// </exception>
	public virtual ProcessResult RunHookIfPresent(Repository repository, string hookName, string[] args, OutputStream outRedirect, OutputStream errRedirect, string stdinArgs) {
		return new ProcessResult(ProcessResult.Status.NotSupported);
	}

	/// <summary>
	/// See
	/// <see cref="FS.RunHookIfPresent"/>
	/// . Should only be called by FS supporting shell scripts execution.
	/// </summary>
	/// <param name="repository">The repository for which a hook should be run.</param>
	/// <param name="hookName">The name of the hook to be executed.</param>
	/// <param name="args">
	/// Arguments to pass to this hook. Cannot be <c>null</c>,
	///            but can be an empty array.
	/// </param>
	/// <param name="outRedirect">
	/// A print stream on which to redirect the hook's stdout. Can be
	///            <c>null</c>, in which case the hook's standard output
	///            will be lost.
	/// </param>
	/// <param name="errRedirect">
	/// A print stream on which to redirect the hook's stderr. Can be
	///            <c>null</c>, in which case the hook's standard error
	///            will be lost.
	/// </param>
	/// <param name="stdinArgs">
	/// A string to pass on to the standard input of the hook. May be
	///            <c>null</c>.
	/// </param>
	/// <returns>The ProcessResult describing this hook's execution.</returns>
	/// <exception cref="JGitInternalException">
	/// if we fail to run the hook somehow. Causes may include an
	///             interrupted process or I/O errors.
	/// </exception>
	protected internal virtual ProcessResult InternalRunHookIfPresent(Repository repository, string hookName, string[] args, OutputStream outRedirect, OutputStream errRedirect, string stdinArgs) {
		File hookFile = FindHook(repository, hookName);
		if (hookFile == null || hookName == null) {
			return new ProcessResult(ProcessResult.Status.NotPresent);
		}
		File runDirectory = GetRunDirectory(repository, hookName);
		if (runDirectory == null) {
			return new ProcessResult(ProcessResult.Status.NotPresent);
		}
		string cmd = hookFile.GetAbsolutePath();
		ProcessBuilder hookProcess = RunInShell(ShellQuote(cmd), args);
		hookProcess.Directory(runDirectory.GetAbsoluteFile());
		Map<string, string> environment = hookProcess.Environment();
		environment.Put(Constants.GitDirKey, repository.Directory.GetAbsolutePath());
		if (!repository.IsBare) {
			environment.Put(Constants.GitCommonDirKey, repository.CommonDirectory.GetAbsolutePath());
			environment.Put(Constants.GitWorkTreeKey, repository.WorkTree.GetAbsolutePath());
		}
		try {
			return new ProcessResult(RunProcess(hookProcess, outRedirect, errRedirect, stdinArgs), ProcessResult.Status.Ok);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionCaughtDuringExecutionOfHook, hookName), e);
		}
		catch (System.Threading.ThreadInterruptedException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionHookExecutionInterrupted, hookName), e);
		}
	}

	/// <summary>
	/// Quote a string (such as a file system path obtained from a Java
	/// <c>File</c> or <c>Path</c> object) such that it can be passed as first
	/// argument to <see cref="FS.RunInShell"/>.
	/// </summary>
	/// <param name="cmd">the String to quote</param>
	/// <returns>the quoted string</returns>
	/// <remarks>This default implementation returns the string unchanged.</remarks>
	internal virtual string ShellQuote(string cmd) {
		return cmd;
	}

	/// <summary>Tries to find a hook matching the given one in the given repository.</summary>
	/// <param name="repository">The repository within which to find a hook.</param>
	/// <param name="hookName">The name of the hook we're trying to find.</param>
	/// <returns>
	/// The <c>java.io.File</c> containing this particular hook if it
	///         exists in the given repository, <c>null</c> otherwise.
	/// </returns>
	public virtual File FindHook(Repository repository, string hookName) {
		if (hookName == null) {
			return null;
		}
		File hookDir = GetHooksDirectory(repository);
		if (hookDir == null) {
			return null;
		}
		File hookFile = new File(hookDir, hookName);
		if (hookFile.IsAbsolute()) {
			if (!hookFile.Exists() || (Detected.SupportsExecute() && !Detected.CanExecute(hookFile))) {
				return null;
			}
		}
		else {
			try {
				File runDirectory = GetRunDirectory(repository, hookName);
				if (runDirectory == null) {
					return null;
				}
				Path hookPath = runDirectory.GetAbsoluteFile().ToPath().Resolve(hookFile.ToPath());
				FS fs = repository.FS;
				if (fs == null) {
					fs = Detected;
				}
				if (!Files.Exists(hookPath) || (fs.SupportsExecute() && !fs.CanExecute(hookPath.ToFile()))) {
					return null;
				}
				hookFile = hookPath.ToFile();
			}
			catch (InvalidPathException e) {
				Log.Warn(MessageFormat.Format(JGitText.Get().invalidHooksPath, hookFile));
				return null;
			}
		}
		return hookFile;
	}

	private File GetRunDirectory(Repository repository, string hookName) {
		if (repository.IsBare) {
			return repository.Directory;
		}
		switch (hookName) {
		case "pre-receive":
		//$NON-NLS-1$
		case "update":
		//$NON-NLS-1$
		case "post-receive":
		//$NON-NLS-1$
		case "post-update":
		//$NON-NLS-1$
		case "push-to-checkout":
			//$NON-NLS-1$
			return repository.CommonDirectory;
		default:
			return repository.WorkTree;
		}
	}

	private File GetHooksDirectory(Repository repository) {
		Config config = repository.GetConfig();
		string hooksDir = config.GetString(ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeyHooksPath);
		if (hooksDir != null) {
			return new File(hooksDir);
		}
		File dir = repository.CommonDirectory;
		return dir == null ? null : new File(dir, Constants.Hooks);
	}

	/// <summary>
	/// Runs the given process until termination, clearing its stdout and stderr
	/// streams on-the-fly.
	/// </summary>
	/// <param name="processBuilder">The process builder configured for this process.</param>
	/// <param name="outRedirect">
	/// A OutputStream on which to redirect the processes stdout. Can
	///            be <c>null</c>, in which case the processes standard
	///            output will be lost.
	/// </param>
	/// <param name="errRedirect">
	/// A OutputStream on which to redirect the processes stderr. Can
	///            be <c>null</c>, in which case the processes standard
	///            error will be lost.
	/// </param>
	/// <param name="stdinArgs">
	/// A string to pass on to the standard input of the hook. Can be
	///            <c>null</c>.
	/// </param>
	/// <returns>the exit value of this process.</returns>
	/// <exception cref="System.IO.IOException">if an I/O error occurs while executing this process.</exception>
	/// <exception cref="System.Threading.ThreadInterruptedException">
	/// if the current thread is interrupted while waiting for the
	///             process to end.
	/// </exception>
	public virtual int RunProcess(ProcessBuilder processBuilder, OutputStream outRedirect, OutputStream errRedirect, string stdinArgs) {
		InputStream @in = (stdinArgs == null) ? null : new ByteArrayInputStream(stdinArgs.GetBytes(StandardCharsets.UTF_8));
		return RunProcess(processBuilder, outRedirect, errRedirect, @in);
	}

	/// <summary>
	/// Runs the given process until termination, clearing its stdout and stderr
	/// streams on-the-fly.
	/// </summary>
	/// <param name="processBuilder">The process builder configured for this process.</param>
	/// <param name="outRedirect">
	/// An OutputStream on which to redirect the processes stdout. Can
	///            be <c>null</c>, in which case the processes standard
	///            output will be lost.
	/// </param>
	/// <param name="errRedirect">
	/// An OutputStream on which to redirect the processes stderr. Can
	///            be <c>null</c>, in which case the processes standard
	///            error will be lost.
	/// </param>
	/// <param name="inRedirect">
	/// An InputStream from which to redirect the processes stdin. Can
	///            be <c>null</c>, in which case the process doesn't get
	///            any data over stdin. It is assumed that the whole InputStream
	///            will be consumed by the process. The method will close the
	///            inputstream after all bytes are read.
	/// </param>
	/// <returns>the return code of this process.</returns>
	/// <exception cref="System.IO.IOException">if an I/O error occurs while executing this process.</exception>
	/// <exception cref="System.Threading.ThreadInterruptedException">
	/// if the current thread is interrupted while waiting for the
	///             process to end.
	/// </exception>
	public virtual int RunProcess(ProcessBuilder processBuilder, OutputStream outRedirect, OutputStream errRedirect, InputStream inRedirect) {
		ExecutorService executor = Executors.NewFixedThreadPool(2);
		Process process = null;
		// We'll record the first I/O exception that occurs, but keep on trying
		// to dispose of our open streams and file handles
		System.IO.IOException ioException = null;
		try {
			process = processBuilder.Start();
			executor.Execute(new FS.StreamGobbler(process.GetErrorStream(), errRedirect));
			executor.Execute(new FS.StreamGobbler(process.GetInputStream(), outRedirect));
			OutputStream outputStream = process.GetOutputStream();
			try {
				if (inRedirect != null) {
					(new FS.StreamGobbler(inRedirect, outputStream)).Copy();
				}
			}
			finally {
				try {
					outputStream.Close();
				}
				catch (System.IO.IOException e) {
					// When the process exits before consuming the input, the OutputStream
					// is replaced with the null output stream. This null output stream
					// throws IOException for all write calls. When StreamGobbler fails to
					// flush the buffer because of this, this close call tries to flush it
					// again. This causes another IOException. Since we ignore the
					// IOException in StreamGobbler, we also ignore the exception here.
				}
			}
			return process.WaitFor();
		}
		catch (System.IO.IOException e) {
			ioException = e;
		}
		finally {
			ShutdownAndAwaitTermination(executor);
			if (process != null) {
				try {
					process.WaitFor();
				}
				catch (System.Threading.ThreadInterruptedException e) {
					// Thrown by the outer try.
					// Swallow this one to carry on our cleanup, and clear the
					// interrupted flag (processes throw the exception without
					// clearing the flag).
					Thread.Interrupted();
				}
				// A process doesn't clean its own resources even when destroyed
				// Explicitly try and close all three streams, preserving the
				// outer I/O exception if any.
				if (inRedirect != null) {
					inRedirect.Close();
				}
				try {
					process.GetErrorStream().Close();
				}
				catch (System.IO.IOException e) {
					ioException = ioException != null ? ioException : e;
				}
				try {
					process.GetInputStream().Close();
				}
				catch (System.IO.IOException e) {
					ioException = ioException != null ? ioException : e;
				}
				try {
					process.GetOutputStream().Close();
				}
				catch (System.IO.IOException e) {
					ioException = ioException != null ? ioException : e;
				}
				process.Destroy();
			}
		}
		// We can only be here if the outer try threw an IOException.
		throw ioException;
	}

	/// <summary>
	/// Shuts down an <c>ExecutorService</c> in two phases, first by calling
	/// <c>shutdown</c> to reject incoming tasks, and
	/// then calling <c>shutdownNow</c>, if
	/// necessary, to cancel any lingering tasks. Returns true if the pool has
	/// been properly shutdown, false otherwise.
	/// </summary>
	/// <param name="pool">the pool to shutdown</param>
	/// <returns>
	/// <c>true</c> if the pool has been properly shutdown,
	///         <c>false</c> otherwise.
	/// </returns>
	private static bool ShutdownAndAwaitTermination(ExecutorService pool) {
		bool hasShutdown = true;
		pool.Shutdown();
		// Disable new tasks from being submitted
		try {
			// Wait a while for existing tasks to terminate
			if (!pool.AwaitTermination(60, TimeUnit.SECONDS)) {
				pool.ShutdownNow();
				// Cancel currently executing tasks
				// Wait a while for tasks to respond to being canceled
				if (!pool.AwaitTermination(60, TimeUnit.SECONDS)) {
					hasShutdown = false;
				}
			}
		}
		catch (System.Threading.ThreadInterruptedException ie) {
			// (Re-)Cancel if current thread also interrupted
			pool.ShutdownNow();
			// Preserve interrupt status
			Thread.CurrentThread().Interrupt();
			hasShutdown = false;
		}
		return hasShutdown;
	}

	/// <summary>Initialize a ProcessBuilder to run a command using the system shell.</summary>
	/// <param name="cmd">
	/// command to execute. This string should originate from the
	///            end-user, and thus is platform specific.
	/// </param>
	/// <param name="args">
	/// arguments to pass to command. These should be protected from
	///            shell evaluation.
	/// </param>
	/// <returns>
	/// a partially completed process builder. Caller should finish
	///         populating directory, environment, and then start the process.
	/// </returns>
	public abstract ProcessBuilder RunInShell(string cmd, string[] args);

	/// <summary>Execute a command defined by a <c>java.lang.ProcessBuilder</c>.</summary>
	/// <param name="pb">The command to be executed</param>
	/// <param name="in">The standard input stream passed to the process</param>
	/// <returns>The result of the executed command</returns>
	/// <exception cref="System.Threading.ThreadInterruptedException">if thread was interrupted</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual FS.ExecutionResult Execute(ProcessBuilder pb, InputStream @in) {
		using (TemporaryBuffer stdout = new TemporaryBuffer.LocalFile(null))
		using (TemporaryBuffer stderr = new TemporaryBuffer.Heap(1024, 1024 * 1024))
		{
			int rc = RunProcess(pb, stdout, stderr, @in);
			return new FS.ExecutionResult(stdout, stderr, rc);
		}
	}

	internal class Holder<V> {
		internal readonly V value;

		internal Holder(V value) {
			this.value = value;
		}
	}

	/// <summary>File attributes we typically care for.</summary>
	public class Attributes {
		/// <summary>Whether this are attributes of a directory</summary>
		/// <value>true if this are the attributes of a directory</value>
		public virtual bool IsDirectory => isDirectory;

		/// <summary>Whether this are attributes of an executable file</summary>
		/// <value>true if this are the attributes of an executable file</value>
		public virtual bool IsExecutable => isExecutable;

		/// <summary>Whether this are the attributes of a symbolic link</summary>
		/// <value>true if this are the attributes of a symbolic link</value>
		public virtual bool IsSymbolicLink => isSymbolicLink;

		/// <summary>Whether this are the attributes of a regular file</summary>
		/// <value>true if this are the attributes of a regular file</value>
		public virtual bool IsRegularFile => isRegularFile;

		/// <summary>Get the file creation time</summary>
		/// <value>the time when the file was created</value>
		public virtual long CreationTime => creationTime;

		/// <summary>Get the time when this object was last modified</summary>
		/// <value>the time when this object was last modified</value>
		public virtual Instant LastModifiedInstant => lastModifiedInstant;

		internal readonly bool isDirectory;

		internal readonly bool isSymbolicLink;

		internal readonly bool isRegularFile;

		internal readonly long creationTime;

		internal readonly Instant lastModifiedInstant;

		internal readonly bool isExecutable;

		internal readonly global::Sharpen.File file;

		internal readonly bool exists;

		/// <summary>file length</summary>
		protected internal long length = -1;

		internal readonly FS fs;

		internal Attributes(FS fs, global::Sharpen.File file, bool exists, bool isDirectory, bool isExecutable, bool isSymbolicLink, bool isRegularFile, long creationTime, Instant lastModifiedInstant, long length) {
			this.fs = fs;
			this.file = file;
			this.exists = exists;
			this.isDirectory = isDirectory;
			this.isExecutable = isExecutable;
			this.isSymbolicLink = isSymbolicLink;
			this.isRegularFile = isRegularFile;
			this.creationTime = creationTime;
			this.lastModifiedInstant = lastModifiedInstant;
			this.length = length;
		}

		/// <summary>
		/// Constructor when there are issues with reading. All attributes except
		/// given will be set to the default values.
		/// </summary>
		/// <param name="path">file path</param>
		/// <param name="fs">FS to use</param>
		public Attributes(global::Sharpen.File path, FS fs) : this(fs, path, false, false, false, false, false, 0L, Instant.EPOCH, 0L) {
		}

		/// <summary>Get the length of this file</summary>
		/// <value>length of this file object</value>
		public virtual long Length {
			get {
				if (length == -1) {
					return length = file.Length();
				}
				return length;
			}
		}

		/// <summary>Get the filename</summary>
		/// <value>the filename</value>
		public virtual string Name => file.GetName();

		/// <summary>Get the file the attributes apply to</summary>
		/// <value>the file the attributes apply to</value>
		public virtual global::Sharpen.File File => file;

		internal virtual bool Exists() {
			return exists;
		}
	}

	/// <summary>Get the file attributes we care for.</summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <returns>the file attributes we care for.</returns>
	public virtual FS.Attributes GetAttributes(File path) {
		bool isDirectory = IsDirectory(path);
		bool isFile = !isDirectory && path.IsFile();
		System.Diagnostics.Debug.Assert(path.Exists() == isDirectory || isFile);
		bool exists = isDirectory || isFile;
		bool canExecute = exists && !isDirectory && CanExecute(path);
		bool isSymlink = false;
		Instant lastModified = exists ? LastModifiedInstant(path) : Instant.EPOCH;
		long createTime = 0L;
		return new FS.Attributes(this, path, exists, isDirectory, canExecute, isSymlink, isFile, createTime, lastModified, -1);
	}

	/// <summary>Normalize the unicode path to composed form.</summary>
	/// <param name="file">a <c>java.io.File</c> object.</param>
	/// <returns>NFC-format File</returns>
	public virtual File Normalize(File file) {
		return file;
	}

	/// <summary>Normalize the unicode path to composed form.</summary>
	/// <param name="name">path name</param>
	/// <returns>NFC-format string</returns>
	public virtual string Normalize(string name) {
		return name;
	}

	/// <summary>Get common dir path.</summary>
	/// <param name="dir">the .git folder</param>
	/// <returns>common dir path</returns>
	/// <exception cref="System.IO.IOException">if commondir file can't be read</exception>
	public virtual File GetCommonDir(File dir) {
		// first the GIT_COMMON_DIR is same as GIT_DIR
		File commonDir = dir;
		// now check if commondir file exists (e.g. worktree repository)
		File commonDirFile = new File(dir, Constants.CommondirFile);
		if (commonDirFile.IsFile()) {
			string commonDirPath = (Strings.New(IO.ReadFully(commonDirFile))).TrimAscii();
			commonDir = new File(commonDirPath);
			if (!commonDir.IsAbsolute()) {
				commonDir = (new File(dir, commonDirPath)).GetCanonicalFile();
			}
		}
		return commonDir;
	}

	/// <summary>
	/// This runnable will consume an input stream's content into an output
	/// stream as soon as it gets available.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Typically used to empty processes' standard output and error, preventing
	/// them to choke.
	/// </para>
	/// <para>
	/// Note that a <c>StreamGobbler</c> will never close either of its
	/// streams.
	/// </para>
	/// </remarks>
	internal class StreamGobbler : Runnable {
		internal InputStream @in;

		internal OutputStream @out;

		public StreamGobbler(InputStream stream, OutputStream output) {
			this.@in = stream;
			this.@out = output;
		}

		public virtual void Run() {
			try {
				Copy();
			}
			catch (System.IO.IOException e) {
				// Do nothing on read failure; leave streams open.
			}
		}

		internal virtual void Copy() {
			bool writeFailure = false;
			byte[] buffer = new byte[4096];
			int readBytes;
			while ((readBytes = @in.Read(buffer)) != -1) {
				// Do not try to write again after a failure, but keep
				// reading as long as possible to prevent the input stream
				// from choking.
				if (!writeFailure && @out != null) {
					try {
						@out.Write(buffer, 0, readBytes);
						@out.Flush();
					}
					catch (System.IO.IOException e) {
						writeFailure = true;
					}
				}
			}
		}
	}
}
