/*
 * Copyright (C) 2019 Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using BlockSource = NGit.Internal.Storage.Io.BlockSource;
using Config = NGit.Config;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using FileUtils = NGit.Util.FileUtils;
using LockFailedException = NGit.Errors.LockFailedException;
using ReftableCompactor = NGit.Internal.Storage.Reftable.ReftableCompactor;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;
using ReftableWriter = NGit.Internal.Storage.Reftable.ReftableWriter;
using SystemReader = NGit.Util.SystemReader;

/// <summary>
/// A mutable stack of reftables on local filesystem storage. Not thread-safe.
/// This is an AutoCloseable because this object owns the file handles to the
/// open reftables.
/// </summary>
public class FileReftableStack : AutoCloseable {
	internal class StackEntry {
		internal string name;

		internal ReftableReader reftableReader;
	}

	private global::NGit.Internal.Storage.Reftable.MergedReftable mergedReftable;

	private List<FileReftableStack.StackEntry> stack;

	private AtomicReference<FileSnapshot> snapshot = new AtomicReference<FileSnapshot>(FileSnapshot.Dirty);

	private long lastNextUpdateIndex;

	private readonly File tablesListFile;

	private readonly File reftableDir;

	private readonly Runnable onChange;

	private readonly SecureRandom random = new SecureRandom();

	private readonly Supplier<Config> configSupplier;

	// Used for stats & testing.
	internal class CompactionStats {
		internal long tables;

		internal long bytes;

		internal int attempted;

		internal int failed;

		internal long refCount;

		internal long logCount;

		internal CompactionStats() {
			tables = 0;
			bytes = 0;
			attempted = 0;
			failed = 0;
			logCount = 0;
			refCount = 0;
		}
	}

	private readonly FileReftableStack.CompactionStats stats;

	private readonly CoreConfig.TrustStat trustTablesListStat;

	/// <summary>Creates a stack corresponding to the list of reftables in the argument</summary>
	/// <param name="reftableDir">the dir holding the tables.</param>
	/// <param name="onChange">hook to call if we notice a new write</param>
	/// <param name="configSupplier">Config supplier</param>
	/// <exception cref="System.IO.IOException">on I/O problems</exception>
	public FileReftableStack(File reftableDir, Runnable onChange, Supplier<Config> configSupplier) {
		this.tablesListFile = new File(reftableDir, Constants.TablesList);
		this.reftableDir = reftableDir;
		this.stack = new ArrayList<FileReftableStack.StackEntry>();
		this.configSupplier = configSupplier;
		this.onChange = onChange;
		// skip event notification
		lastNextUpdateIndex = 0;
		Reload();
		stats = new FileReftableStack.CompactionStats();
		trustTablesListStat = configSupplier.Get().Get<CoreConfig>(CoreConfig.Key).TrustTablesListStat;
	}

	internal virtual FileReftableStack.CompactionStats Stats => stats;

	/// <summary>Reloads the stack, potentially reusing opened reftableReaders.</summary>
	/// <param name="names">holds the names of the tables to load.</param>
	/// <exception cref="System.IO.FileNotFoundException">load must be retried.</exception>
	/// <exception cref="System.IO.IOException">on other IO errors.</exception>
	private void ReloadOnce(List<string> names) {
		Map<string, ReftableReader> current = stack.Stream().Collect<Map<string, ReftableReader>, object>(Collectors.ToMap<FileReftableStack.StackEntry, string, ReftableReader>(new FunctionLambda<FileReftableStack.StackEntry, string>((e) => e.name), new FunctionLambda<FileReftableStack.StackEntry, ReftableReader>((e) => e.reftableReader)));
		List<ReftableReader> newTables = new ArrayList<ReftableReader>();
		List<FileReftableStack.StackEntry> newStack = new ArrayList<FileReftableStack.StackEntry>(stack.Size() + 1);
		try {
			foreach (string name in names) {
				FileReftableStack.StackEntry entry = new FileReftableStack.StackEntry();
				entry.name = name;
				ReftableReader t = null;
				if (current.ContainsKey(name)) {
					t = current.Remove(name);
				}
				else {
					File subtable = new File(reftableDir, name);
					FileInputStream @is;
					@is = new FileInputStream(subtable);
					t = new ReftableReader(BlockSource.From(@is));
					newTables.Add(t);
				}
				entry.reftableReader = t;
				newStack.Add(entry);
			}
			// survived without exceptions: swap in new stack, and close
			// dangling tables.
			stack = newStack;
			newTables.Clear();
			current.Values().ForEach(new ConsumerLambda<ReftableReader>((r) => {
				try {
					r.Close();
				}
				catch (System.IO.IOException e) {
					throw new AssertionError(e);
				}
			}));
		}
		finally {
			newTables.ForEach(new ConsumerLambda<ReftableReader>((t) => {
				try {
					t.Close();
				}
				catch (System.IO.IOException ioe) {
					// reader close should not generate errors.
					throw new AssertionError(ioe);
				}
			}));
		}
	}

	internal virtual void Reload() {
		// Try for 2.5 seconds.
		long deadline = JavaSystem.CurrentTimeMillis() + 2500;
		// A successful reftable transaction is 2 atomic file writes
		// (open, write, close, rename), which a fast Linux system should be
		// able to do in about ~200us. So 1 ms should be ample time.
		long min = 1;
		long max = 1000;
		long delay = 0;
		bool success = false;
		// Don't check deadline for the first 3 retries, so we can step with a
		// debugger without worrying about deadlines.
		int tries = 0;
		while (tries < 3 || JavaSystem.CurrentTimeMillis() < deadline) {
			List<string> names = ReadTableNames();
			tries++;
			try {
				ReloadOnce(names);
				success = true;
				break;
			}
			catch (System.IO.FileNotFoundException e) {
				List<string> changed = ReadTableNames();
				if (changed.Equals(names)) {
					throw e;
				}
			}
			delay = FileUtils.Delay(delay, min, max);
			try {
				Thread.Sleep(delay);
			}
			catch (System.Threading.ThreadInterruptedException e) {
				Thread.CurrentThread().Interrupt();
				throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			}
		}
		if (!success) {
			throw new LockFailedException(tablesListFile);
		}
		mergedReftable = new global::NGit.Internal.Storage.Reftable.MergedReftable(stack.Stream().Map<ReftableReader>(new FunctionLambda<FileReftableStack.StackEntry, ReftableReader>((x) => x.reftableReader)).Collect<List<ReftableReader>, object>(Collectors.ToList<ReftableReader>()));
		long curr = NextUpdateIndex();
		if (lastNextUpdateIndex > 0 && lastNextUpdateIndex != curr && onChange != null) {
			onChange.Run();
		}
		lastNextUpdateIndex = curr;
	}

	/// <summary>Get merged reftable</summary>
	/// <value>the merged reftable</value>
	public virtual global::NGit.Internal.Storage.Reftable.MergedReftable MergedReftable => mergedReftable;

	/// <summary>
	/// Writer is a callable that writes data to a reftable under construction.
	/// It should set the min/max update index, and then write refs and/or logs.
	/// It should not call finish() on the writer.
	/// </summary>
	[Sharpen.JavaName("Writer")]
	public interface IWriter {
		/// <summary>Write data to reftable</summary>
		/// <param name="w">writer to use</param>
		/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
		void Call(ReftableWriter w);
	}

	public sealed class WriterLambda(System.Action<ReftableWriter> body) : IWriter {
		public void Call(ReftableWriter a0) {
			body(a0);
		}
	}

	private List<string> ReadTableNames() {
		FileSnapshot old;
		List<string> names = new ArrayList<string>(stack.Size() + 1);
		old = snapshot.Get();
		try {
			using (BufferedReader br = new BufferedReader(new InputStreamReader(new FileInputStream(tablesListFile), StandardCharsets.UTF_8)))
			{
				string line;
				while ((line = br.ReadLine()) != null) {
					if (!line.IsEmpty()) {
						names.Add(line);
					}
				}
				snapshot.CompareAndSet(old, FileSnapshot.Save(tablesListFile));
			}
		}
		catch (System.IO.FileNotFoundException e) {
			// file isn't there: empty repository.
			snapshot.CompareAndSet(old, FileSnapshot.MissingFile);
		}
		return names;
	}

	/// <returns>true if the on-disk file corresponds to the in-memory data.</returns>
	/// <exception cref="System.IO.IOException">on IO problem</exception>
	internal virtual bool IsUpToDate() {
		try {
			switch (trustTablesListStat.Ordinal()) {
			case 0 /* NEVER */:
				break;
			case 2 /* AFTER_OPEN */:
				try {
					using (InputStream _ = Files.NewInputStream(reftableDir.ToPath()))
					{
						// open the refs/reftable/ directory to refresh attributes
						// of reftable files and the tables.list file listing their
						// names (on some NFS clients)
					}
				}
				catch (System.IO.IOException ignored) {
					// best effort, opening a directory fails on some
					// platforms, e.g. Windows
				}
				goto case 1 /* ALWAYS */;
			//$FALL-THROUGH$
			case 1 /* ALWAYS */:
				if (!snapshot.Get().IsModified(tablesListFile)) {
					return true;
				}
				break;
			case 3 /* INHERIT */:
				// only used in CoreConfig internally
				throw new System.InvalidOperationException();
			}
			List<string> names = ReadTableNames();
			if (names.Size() != stack.Size()) {
				return false;
			}
			for (int i = 0; i < names.Size(); i++) {
				if (!names.Get(i).Equals(stack.Get(i).name)) {
					return false;
				}
			}
		}
		catch (System.IO.FileNotFoundException e) {
			return stack.IsEmpty();
		}
		return true;
	}

	/// <inheritdoc/>
	public virtual void Close() {
		foreach (FileReftableStack.StackEntry entry in stack) {
			try {
				entry.reftableReader.Close();
			}
			catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
				// we are reading; this should never fail.
				throw new AssertionError(e);
			}
		}
	}

	private long NextUpdateIndex() {
		return stack.Size() > 0 ? stack.Get(stack.Size() - 1).reftableReader.MaxUpdateIndex() + 1 : 1;
	}

	private string Filename(long low, long high) {
		return Strings.Format("%012x-%012x-%08x", Long.ValueOf(low), Long.ValueOf(high), Integer.ValueOf(random.NextInt()));
	}

	/// <summary>
	/// Tries to add a new reftable to the stack. Returns true if it succeeded,
	/// or false if there was a lock failure, due to races with other processes.
	/// This is package private so FileReftableDatabase can call into here.
	/// </summary>
	/// <param name="w">writer to write data to a reftable under construction</param>
	/// <returns>true if the transaction was successful.</returns>
	/// <exception cref="System.IO.IOException">on I/O problems</exception>
	public virtual bool AddReftable(FileReftableStack.IWriter w) {
		LockFile @lock = new LockFile(tablesListFile);
		try {
			if (!@lock.LockForAppend()) {
				return false;
			}
			if (!IsUpToDate()) {
				return false;
			}
			string fn = Filename(NextUpdateIndex(), NextUpdateIndex());
			File tmpTable = File.CreateTempFile(fn + "_", ".ref", reftableDir);
			ReftableWriter.Stats s;
			using (FileOutputStream fos = new FileOutputStream(tmpTable))
			{
				ReftableWriter rw = new ReftableWriter(ReftableConfig(), fos);
				w.Call(rw);
				rw.Finish();
				s = rw.GetStats();
			}
			if (s.MinUpdateIndex() < NextUpdateIndex()) {
				return false;
			}
			// The spec says to name log-only files with .log, which is somewhat
			// pointless given compaction, but we do so anyway.
			fn += (s.RefCount() > 0 ? ".ref" : ".log");
			File dest = new File(reftableDir, fn);
			FileUtils.Rename(tmpTable, dest, StandardCopyOption.ATOMIC_MOVE);
			@lock.Write((fn + "\n").GetBytes(StandardCharsets.UTF_8));
			if (!@lock.Commit()) {
				FileUtils.Delete(dest);
				return false;
			}
			Reload();
			AutoCompact();
		}
		finally {
			@lock.Unlock();
		}
		return true;
	}

	private global::NGit.Internal.Storage.Reftable.ReftableConfig ReftableConfig() {
		return new global::NGit.Internal.Storage.Reftable.ReftableConfig(configSupplier.Get());
	}

	/// <summary>Write the reftable for the given range into a temp file.</summary>
	/// <param name="first">index of first stack entry to be written</param>
	/// <param name="last">index of last stack entry to be written</param>
	/// <returns>the file holding the replacement table.</returns>
	/// <exception cref="System.IO.IOException">on I/O problem</exception>
	private File CompactLocked(int first, int last) {
		string fn = Filename(first, last);
		File tmpTable = File.CreateTempFile(fn + "_", ".ref", reftableDir);
		using (FileOutputStream fos = new FileOutputStream(tmpTable))
		{
			ReftableCompactor c = (new ReftableCompactor(fos)).SetConfig(ReftableConfig()).SetIncludeDeletes(first > 0);
			List<ReftableReader> compactMe = new ArrayList<ReftableReader>();
			long totalBytes = 0;
			for (int i = first; i <= last; i++) {
				compactMe.Add(stack.Get(i).reftableReader);
				totalBytes += stack.Get(i).reftableReader.Size();
			}
			c.AddAll(compactMe);
			c.Compact();
			// Even though the compaction did not definitely succeed, we keep
			// tally here as we've expended the effort.
			stats.bytes += totalBytes;
			stats.tables += first - last + 1;
			stats.attempted++;
			stats.refCount += c.Stats.RefCount();
			stats.logCount += c.Stats.LogCount();
		}
		return tmpTable;
	}

	/// <summary>
	/// Compacts a range of the stack, following the file locking protocol
	/// documented in the spec.
	/// </summary>
	/// <param name="first">index of first stack entry to be considered in compaction</param>
	/// <param name="last">index of last stack entry to be considered in compaction</param>
	/// <returns>true if a compaction was successfully applied.</returns>
	/// <exception cref="System.IO.IOException">on I/O problem</exception>
	internal virtual bool CompactRange(int first, int last) {
		if (first >= last) {
			return true;
		}
		LockFile @lock = new LockFile(tablesListFile);
		File tmpTable = null;
		List<LockFile> subtableLocks = new ArrayList<LockFile>();
		try {
			if (!@lock.Lock()) {
				return false;
			}
			if (!IsUpToDate()) {
				return false;
			}
			List<File> deleteOnSuccess = new ArrayList<File>();
			for (int i = first; i <= last; i++) {
				File f = new File(reftableDir, stack.Get(i).name);
				LockFile lf = new LockFile(f);
				if (!lf.Lock()) {
					return false;
				}
				subtableLocks.Add(lf);
				deleteOnSuccess.Add(f);
			}
			@lock.Unlock();
			@lock = null;
			tmpTable = CompactLocked(first, last);
			@lock = new LockFile(tablesListFile);
			if (!@lock.Lock()) {
				return false;
			}
			if (!IsUpToDate()) {
				return false;
			}
			string fn = Filename(stack.Get(first).reftableReader.MinUpdateIndex(), stack.Get(last).reftableReader.MaxUpdateIndex());
			// The spec suggests to use .log for log-only tables, and collect
			// all log entries in a single file at the bottom of the stack. That would
			// require supporting overlapping ranges for the different tables. For the
			// sake of simplicity, we simply ignore this and always produce a log +
			// ref combined table.
			fn += ".ref";
			//$NON-NLS-1$
			File dest = new File(reftableDir, fn);
			FileUtils.Rename(tmpTable, dest, StandardCopyOption.ATOMIC_MOVE);
			tmpTable = null;
			StringBuilder sb = new StringBuilder();
			for (int i = 0; i < first; i++) {
				sb.Append(stack.Get(i).name + "\n");
				//$NON-NLS-1$
			}
			sb.Append(fn + "\n");
			//$NON-NLS-1$
			for (int i = last + 1; i < stack.Size(); i++) {
				sb.Append(stack.Get(i).name + "\n");
				//$NON-NLS-1$
			}
			@lock.Write(sb.ToString().GetBytes(StandardCharsets.UTF_8));
			if (!@lock.Commit()) {
				dest.Delete();
				return false;
			}
			Reload();
			foreach (File f in deleteOnSuccess) {
				try {
					Files.Delete(f.ToPath());
				}
				catch (System.IO.IOException e) {
					// Ignore: this can happen on Windows in case of concurrent processes.
					// leave the garbage and continue.
					if (!SystemReader.GetInstance().IsWindows) {
						throw e;
					}
				}
			}
			return true;
		}
		finally {
			if (tmpTable != null) {
				tmpTable.Delete();
			}
			foreach (LockFile lf in subtableLocks) {
				lf.Unlock();
			}
			if (@lock != null) {
				@lock.Unlock();
			}
		}
	}

	/// <summary>Calculate an approximate log2.</summary>
	/// <param name="sz">the number to compute an approximate log2 for</param>
	/// <returns>log2</returns>
	internal static int Log(long sz) {
		long @base = 2;
		if (sz <= 0) {
			throw new System.ArgumentException("log2 negative");
			//$NON-NLS-1$
		}
		int l = 0;
		while (sz > 0) {
			l++;
			sz /= @base;
		}
		return l - 1;
	}

	/// <summary>
	/// A segment is a consecutive list of reftables of the same approximate
	/// size.
	/// </summary>
	internal class Segment {
		// the approximate log_2 of the size.
		internal int log;

		// The total bytes in this segment
		internal long bytes;

		internal int start;

		internal int end;

		// exclusive.
		internal virtual int Size() {
			return end - start;
		}

		internal Segment(int start, int end, int log, long bytes) {
			this.log = log;
			this.start = start;
			this.end = end;
			this.bytes = bytes;
		}

		internal Segment() : this(0, 0, 0, 0) {
		}

		public override int GetHashCode() {
			return 0;
			// appease error-prone
		}

		public override bool Equals(object other) {
			if (other == null) {
				return false;
			}
			if (!(other is FileReftableStack.Segment)) {
				return false;
			}
			FileReftableStack.Segment o = (FileReftableStack.Segment)other;
			return o.bytes == bytes && o.log == log && o.start == start && o.end == end;
		}

		public override string ToString() {
			return Strings.Format("{ [%d,%d) l=%d sz=%d }", start, end, log, bytes);
		}
	}

	internal static List<FileReftableStack.Segment> SegmentSizes(long[] sizes) {
		List<FileReftableStack.Segment> segments = new ArrayList<FileReftableStack.Segment>();
		FileReftableStack.Segment cur = new FileReftableStack.Segment();
		for (int i = 0; i < sizes.Length; i++) {
			int l = Log(sizes[i]);
			if (l != cur.log && cur.bytes > 0) {
				segments.Add(cur);
				cur = new FileReftableStack.Segment();
				cur.start = i;
				cur.log = l;
			}
			cur.log = l;
			cur.end = i + 1;
			cur.bytes += sizes[i];
		}
		segments.Add(cur);
		return segments;
	}

	private static Optional<FileReftableStack.Segment> AutoCompactCandidate(long[] sizes) {
		if (sizes.Length == 0) {
			return Optional.Empty<FileReftableStack.Segment>();
		}
		// The cost of compaction is proportional to the size, and we want to
		// avoid frequent large compactions. We do this by playing the game 2048
		// here: first compact together the smallest tables if there are more
		// than one. Then try to see if the result will be big enough to match
		// up with next up.
		List<FileReftableStack.Segment> segments = SegmentSizes(sizes);
		segments = segments.Stream().Filter(new PredicateLambda<FileReftableStack.Segment>((s) => s.Size() > 1)).Collect<List<FileReftableStack.Segment>, object>(Collectors.ToList<FileReftableStack.Segment>());
		if (segments.IsEmpty()) {
			return Optional.Empty<FileReftableStack.Segment>();
		}
		Optional<FileReftableStack.Segment> optMinSeg = segments.Stream().Min(Comparator.Comparing<FileReftableStack.Segment, int?>(new FunctionLambda<FileReftableStack.Segment, int?>((s) => Integer.ValueOf(s.log))));
		// Input is non-empty, so always present.
		FileReftableStack.Segment smallCollected = optMinSeg.Get();
		while (smallCollected.start > 0) {
			int prev = smallCollected.start - 1;
			long prevSize = sizes[prev];
			if (Log(smallCollected.bytes) < Log(prevSize)) {
				break;
			}
			smallCollected.start = prev;
			smallCollected.bytes += prevSize;
		}
		return Optional.Of<FileReftableStack.Segment>(smallCollected);
	}

	/// <summary>
	/// Heuristically tries to compact the stack if the stack has a suitable
	/// shape.
	/// </summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void AutoCompact() {
		Optional<FileReftableStack.Segment> cand = AutoCompactCandidate(TableSizes());
		if (cand.IsPresent()) {
			if (!CompactRange(cand.Get().start, cand.Get().end - 1)) {
				stats.failed++;
			}
		}
	}

	// 68b footer, 24b header = 92.
	private static long OVERHEAD = 91;

	private long[] TableSizes() {
		long[] sizes = new long[stack.Size()];
		for (int i = 0; i < stack.Size(); i++) {
			// If we don't subtract the overhead, the file size isn't
			// proportional to the number of entries. This will cause us to
			// compact too often, which is expensive.
			sizes[i] = stack.Get(i).reftableReader.Size() - OVERHEAD;
		}
		return sizes;
	}

	internal virtual void CompactFully() {
		if (!CompactRange(0, stack.Size() - 1)) {
			stats.failed++;
		}
	}
}
