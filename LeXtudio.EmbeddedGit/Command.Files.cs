using NGit;
using NGit.Dircache;
using NGit.Treewalk;
using NGit.Treewalk.Filter;

namespace LeXtudio.EmbeddedGit;

/// <summary>How commands change the index and the files.</summary>
partial class Command
{
	/// <summary>Writes the index with the entries that `change` makes of those that it has.</summary>
	void EditIndex(Func<List<DirCacheEntry>, IEnumerable<DirCacheEntry>> change)
	{
		DirCache index = LockIndex();
		try {
			SetEntries(index, change([.. Entries(index)]));
			index.Write();
			if (!index.Commit())
				throw Fail(128, "fatal: unable to write new index file");
		} finally {
			index.Unlock();
		}
	}

	DirCache LockIndex()
	{
		try {
			return repository.LockDirCache();
		} catch (NGit.Errors.LockFailedException) {
			throw Fail(128, $"fatal: Unable to create '{ToSlashes(repository.GetIndexFile().GetPath())}.lock': File exists.");
		}
	}

	static void SetEntries(DirCache index, IEnumerable<DirCacheEntry> entries)
	{
		DirCacheBuilder builder = index.Builder();
		foreach (DirCacheEntry entry in entries)
			builder.Add(entry);
		builder.Finish();
	}

	static DirCacheEntry NewEntry(string path, int mode, ObjectId id, int stage = 0)
	{
		var entry = new DirCacheEntry(path, stage);
		entry.SetFileMode(FileMode.FromBits(mode));
		entry.SetObjectId(id);
		return entry;
	}

	/// <summary>Puts the content of these files into the index, or takes them out if they are gone.</summary>
	void Stage(IReadOnlyCollection<string> paths)
	{
		if (paths.Count == 0)
			return;
		var wanted = paths.ToHashSet();
		var entries = new List<DirCacheEntry>();
		using ObjectInserter inserter = repository.NewObjectInserter();
		using (var walk = new TreeWalk(repository)) {
			var files = new FileTreeIterator(repository);
			walk.AddTree(files);
			files.SetDirCacheIterator(walk, walk.AddTree(new DirCacheIterator(repository.ReadDirCache())));
			walk.SetFilter(PathFilterGroup.CreateFromStrings([.. paths]));
			while (walk.Next()) {
				if (walk.GetTree<WorkingTreeIterator>(0, typeof(WorkingTreeIterator)) is not { } file)
					continue;
				string path = walk.GetPathString();
				if (FileMode.TREE.Equals(walk.GetRawMode(0))) {
					walk.EnterSubtree();
					continue;
				}
				if (!wanted.Contains(path) || entries.LastOrDefault()?.GetPathString() == path)
					continue;
				var known = walk.GetTree<DirCacheIterator>(1, typeof(DirCacheIterator));
				var entry = new DirCacheEntry(path);
				entry.SetFileMode(file.GetIndexFileMode(known));
				entry.SetLastModified(file.GetEntryLastModifiedInstant());
				if (IsModule(file.GetEntryRawMode()))
					entry.SetObjectId(file.GetEntryObjectId());
				else {
					entry.SetLength(file.GetEntryLength());
					Sharpen.InputStream content = file.OpenEntryStream();
					try {
						entry.SetObjectId(inserter.Insert(Constants.OBJ_BLOB, file.GetEntryContentLength(), content));
					} finally {
						content.Close();
					}
				}
				entries.Add(entry);
			}
		}
		inserter.Flush();
		EditIndex(all => {
			// A file can be where a folder was, and the other way round.
			var added = entries.Select(entry => entry.GetPathString()).ToHashSet();
			var above = entries.SelectMany(entry => FoldersOf(entry.GetPathString())).ToHashSet();
			return all.Where(entry => entry.GetPathString() is var path && !wanted.Contains(path) && !above.Contains(path) && !FoldersOf(path).Any(added.Contains)).Concat(entries);
		});
	}

	/// <summary>Those above a path.</summary>
	static IEnumerable<string> FoldersOf(string path)
	{
		for (int slash = path.LastIndexOf('/'); slash > 0; slash = path.LastIndexOf('/', slash - 1))
			yield return path[..slash];
	}

	/// <summary>The files that a tree has.</summary>
	List<Side> FilesOf(ObjectId tree, PathList? paths = null) => [.. CompareTrees(null, tree, paths).Select(delta => delta.New)];

	/// <summary>Makes the index as a tree is; null has nothing.</summary>
	void ResetIndex(ObjectId? tree, PathList paths)
	{
		List<Side> files = tree == null ? [] : FilesOf(tree, paths);
		EditIndex(all => {
			var known = all.Where(entry => entry.GetStage() == 0 && !entry.IsIntentToAdd()).ToDictionary(entry => entry.GetPathString());
			return all.Where(entry => !paths.Includes(entry.GetPathString()))
				.Concat(files.Select(file => known.TryGetValue(file.Path, out DirCacheEntry? entry) && file.Mode == entry.GetRawMode() && file.Id.Equals((object)entry.GetObjectId()) ? entry : NewEntry(file.Path, file.Mode, file.Id)));
		});
	}

	/// <summary>The line ends that files get, by the settings and by .gitattributes.</summary>
	Dictionary<string, DirCacheCheckout.CheckoutMetadata> FindLineEnds(IReadOnlyCollection<string> paths)
	{
		var found = new Dictionary<string, DirCacheCheckout.CheckoutMetadata>();
		if (paths.Count == 0)
			return found;
		DirCache wanted = DirCache.NewInCore();
		SetEntries(wanted, paths.Select(path => NewEntry(path, FileMode.REGULAR_FILE.GetBits(), none)));
		using var walk = new TreeWalk(repository);
		walk.SetOperationType(TreeWalk.OperationType.CHECKOUT_OP);
		walk.AddTree(new DirCacheIterator(wanted));
		var files = new FileTreeIterator(repository);
		files.SetDirCacheIterator(walk, 0);
		walk.AddTree(files);
		walk.SetFilter(PathFilterGroup.CreateFromStrings([.. paths]));
		while (walk.Next()) {
			if (walk.GetRawMode(0) == 0)
				continue;
			if (walk.IsSubtree())
				walk.EnterSubtree();
			if (!FileMode.TREE.Equals(walk.GetRawMode(0)))
				found[walk.GetPathString()] = new(walk.GetEolStreamType(TreeWalk.OperationType.CHECKOUT_OP), null);
		}
		return found;
	}

	/// <summary>Writes files as the index or a tree has them. The entries get what the index keeps of files.</summary>
	void WriteFiles(IReadOnlyCollection<DirCacheEntry> entries)
	{
		var ends = FindLineEnds([.. entries.Select(entry => entry.GetPathString())]);
		var checkout = new Checkout(repository).SetRecursiveDeletion(true);
		using ObjectReader reader = repository.NewObjectReader();
		int done = 0;
		foreach (DirCacheEntry entry in entries) {
			string path = entry.GetPathString();
			if (IsModule(entry.GetRawMode()))
				checkout.CheckoutGitlink(entry, path);
			else {
				string full = root + path;
				if (new FileInfo(full).LinkTarget != null)
					File.Delete(full); // Never through it.
				checkout.DoCheckout(entry, ends.GetValueOrDefault(path), reader, path);
			}
			ShowProgress("files", ++done, entries.Count);
		}
	}

	/// <summary>Writes one file with this content, as the repository would have it.</summary>
	void WriteFile(string path, byte[] content, bool isProgram)
	{
		string full = root + path;
		if (new FileInfo(full).LinkTarget != null)
			File.Delete(full);
		new Checkout(repository).DoCheckout(new Content(content), FindLineEnds([path]).GetValueOrDefault(path), path);
		if (!OperatingSystem.IsWindows()) {
			UnixFileMode mode = File.GetUnixFileMode(full), programs = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
			if (isProgram != mode.HasFlag(UnixFileMode.UserExecute))
				File.SetUnixFileMode(full, isProgram ? mode | programs : mode & ~programs);
		}
	}

	sealed class Content(byte[] bytes) : DirCacheCheckout.StreamSupplier
	{
		public Sharpen.InputStream Load() => new Sharpen.NetInputStream(new MemoryStream(bytes));
	}

	/// <summary>Makes index and files of one tree those of another one. Changes that are not committed stay, or the command ends with this text.</summary>
	void CheckOut(ObjectId? from, ObjectId to, string conflict) => CheckOut(from, to, () => conflict);

	void CheckOut(ObjectId? from, ObjectId to, Func<string> conflict)
	{
		DirCache index = LockIndex();
		try {
			var checkout = new DirCacheCheckout(repository, from, index, to);
			checkout.SetFailOnConflict(true);
			checkout.SetProgressMonitor(new Monitor(this, "files"));
			checkout.Checkout();
			SayWhatStays(checkout);
		} catch (NGit.Errors.CheckoutConflictException) {
			throw Fail(1, conflict());
		} finally {
			index.Unlock();
		}
	}

	/// <summary>As a tree has them, whatever is there.</summary>
	void ForceOut(ObjectId tree)
	{
		DirCache index = LockIndex();
		try {
			var checkout = new DirCacheCheckout(repository, index, tree);
			checkout.SetFailOnConflict(false);
			checkout.SetProgressMonitor(new Monitor(this, "files"));
			checkout.Checkout();
			SayWhatStays(checkout);
		} finally {
			index.Unlock();
		}
	}

	void SayWhatStays(DirCacheCheckout checkout)
	{
		foreach (string path in checkout.GetToBeDeleted())
			SayError($"warning: unable to delete '{path}'\n");
	}

	/// <summary>NGit's progress as the one of the host.</summary>
	sealed class Monitor(Command command, string? always = null) : ProgressMonitor
	{
		string? phase;
		int done, total;

		public void Start(int count) { }
		public void BeginTask(string title, int work)
		{
			NGit.Internal.JGitText texts = NGit.Internal.JGitText.Get();
			phase = always ?? (title == texts.receivingObjects ? "receive" : title == texts.resolvingDeltas ? "resolve" : title == texts.writingObjects ? "send" : null);
			(done, total) = (0, work);
			if (phase != null && work > 0)
				command.ShowProgress(phase, 0, work);
		}
		public void Update(int completed)
		{
			done += completed;
			if (phase != null && total > 0)
				command.ShowProgress(phase, Math.Min(done, total), total);
		}
		public void EndTask() => phase = null;
		public bool IsCancelled() => command.IsCancelled;
		public void ShowDuration(bool enabled) { }
	}

	/// <summary>What the progress is of: a repository, a remote or a submodule.</summary>
	string progressName = "";
	string lastPhase = "";
	long lastTime;

	void ShowProgress(string phase, long done, long total)
	{
		long time = Environment.TickCount64;
		if (done < total && lastPhase == phase && time - lastTime < 100)
			return;
		(lastPhase, lastTime) = (phase, time);
		run.Progress(progressName, phase, done, total, run.ReceivedBytes);
	}
}
