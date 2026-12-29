using NGit;
using NGit.Dircache;
using NGit.Storage.File;
using NGit.Treewalk;

namespace LeXtudio.EmbeddedGit;

/// <summary>What a look for changes says of files that the index does not have.</summary>
enum Unknown { None, Folders, Files }

/// <summary>One path as a commit, the index and the working tree have it. A mode is 0 where there is nothing.</summary>
sealed class Item(string path)
{
	/// <summary>With "/" at its end for a folder that git does not know.</summary>
	public string Path => path;
	public int HeadMode, IndexMode, FileMode;
	public ObjectId HeadId = ObjectId.ZeroId(), IndexId = ObjectId.ZeroId(), FileId = ObjectId.ZeroId();
	/// <summary>Of a conflict: the base, ours and theirs.</summary>
	public DirCacheEntry?[]? Sides;
	/// <summary>Only the wish to add it is in the index.</summary>
	public bool IsIntent;
	public bool IsUnknown, IsIgnored;
	/// <summary>Of a submodule: another commit, files, and files that it does not know.</summary>
	public bool HasCommit, HasChanges, HasUnknown;

	public bool IsStaged => Sides == null && !IsIntent && (HeadMode != IndexMode || !HeadId.Equals((object)IndexId));
	public bool IsChanged => Sides == null && IndexMode != 0 && (IndexMode != FileMode || !IndexId.Equals((object)FileId) || HasChanges || HasUnknown || IsIntent);
}

/// <summary>One side of a difference.</summary>
sealed class Side(string path, int mode, ObjectId id, bool isFile = false)
{
	public string Path => path;
	public int Mode => mode;
	public ObjectId Id => id;
	/// <summary>The content is that of the working tree.</summary>
	public bool IsFile => isFile;
	public bool IsDirty;
	public byte[]? Content;
}

sealed class Delta(char kind, Side old, Side @new, int score = 0)
{
	/// <summary>A, D, M, T, R, or U for a conflict.</summary>
	public char Kind => kind;
	public Side Old => old;
	public Side New => @new;
	public int Score => score;

	public static Delta Of(Side old, Side @new) => new(old.Mode == 0 ? 'A' : @new.Mode == 0 ? 'D' : (old.Mode ^ @new.Mode) >> 12 != 0 ? 'T' : 'M', old, @new);
}

partial class Command
{
	/// <summary>Finds everything that differs. Without the tree it looks only at index and files, and without `hasFiles` only at tree and index.</summary>
	List<Item> Scan(Repository of, ObjectId? tree, bool hasTree, bool hasFiles, PathList? paths = null, Unknown unknown = Unknown.None, bool hasIgnored = false, bool updatesIndex = false)
	{
		paths ??= PathList.All;
		var items = new List<Item>();
		var fresh = new Dictionary<string, (ObjectId Id, Sharpen.Instant Time, long Length)>();
		DirCache index = of.ReadDirCache();
		using var walk = new TreeWalk(of);
		walk.AddTree(tree == null ? new EmptyTreeIterator() : new CanonicalTreeParser(null, walk.GetObjectReader(), tree));
		walk.AddTree(new DirCacheIterator(index));
		if (hasFiles) {
			var files = new FileTreeIterator(of);
			walk.AddTree(files);
			files.SetDirCacheIterator(walk, 1);
		}
		string? reported = null; // A folder whose unknown files are already in the list.
		Item? last = null;
		while (walk.Next()) {
			string path = walk.GetPathString();
			int head = walk.GetRawMode(0), staged = walk.GetRawMode(1), file = hasFiles ? walk.GetRawMode(2) : 0;
			var at = hasFiles ? walk.GetTree<WorkingTreeIterator>(2, typeof(WorkingTreeIterator)) : null;
			if (reported != null && !path.StartsWith(reported, StringComparison.Ordinal))
				reported = null;
			if (walk.IsSubtree()) {
				if (!paths.Reaches(path) || !hasFiles && walk.IdEqual(0, 1))
					continue;
				bool isKnown = FileMode.TREE.Equals(staged);
				if (!isKnown && FileMode.TREE.Equals(file) && unknown != Unknown.None && reported == null && !IsModule(index.GetEntry(path)?.GetRawMode() ?? 0)) {
					AddUnknown(items, at!, walk.GetObjectReader(), paths, unknown, hasIgnored, false);
					reported = path + "/";
				}
				if (isKnown || hasTree && FileMode.TREE.Equals(head))
					walk.EnterSubtree();
				continue;
			}
			DirCacheEntry? entry = staged == 0 ? null : walk.GetTree<DirCacheIterator>(1, typeof(DirCacheIterator)).GetDirCacheEntry();
			if (entry is { } && entry.GetStage() > 0) {
				if (last?.Path != path || last.Sides == null) {
					if (!paths.Includes(path)) {
						last = null;
						continue;
					}
					items.Add(last = new(path) { Sides = new DirCacheEntry[3], FileMode = FileMode.TREE.Equals(file) ? 0 : file });
					if (last.FileMode != 0)
						last.FileId = at!.GetEntryObjectId();
					if (hasTree && head != 0) {
						last.HeadMode = head;
						last.HeadId = walk.GetObjectId(0);
					}
				}
				last.Sides![entry.GetStage() - 1] = entry;
				continue;
			}
			last = null;
			if (!paths.Includes(path))
				continue;
			bool isThere = file != 0 && !FileMode.TREE.Equals(file);
			var item = new Item(path);
			if (hasTree && head != 0) {
				item.HeadMode = head;
				item.HeadId = walk.GetObjectId(0);
			}
			if (entry != null) {
				item.IndexMode = staged;
				item.IndexId = entry.GetObjectId();
				item.IsIntent = entry.IsIntentToAdd();
				if (!hasFiles || entry.IsSkipWorkTree() || entry.IsAssumeValid()) {
					item.FileMode = staged;
					item.FileId = item.IndexId;
				} else if (isThere) {
					item.FileMode = at!.IsModeDifferent(staged) ? file : staged;
					item.FileId = IsModule(file) && !IsModule(staged) ? ObjectId.ZeroId() : at.GetEntryObjectId();
					if (IsModule(staged) && IsModule(file))
						LookAtSubmodule(of, item);
					else if (updatesIndex && item.FileMode == staged && item.FileId.Equals((object)item.IndexId) && !item.IsIntent && at.CompareMetadata(entry) != WorkingTreeIterator.MetadataDiff.EQUAL)
						fresh[path] = (item.IndexId, at.GetEntryLastModifiedInstant(), at.GetEntryLength());
				} else if (IsModule(staged) && Directory.Exists(System.IO.Path.Combine(of.GetWorkTree().GetPath(), path))) {
					item.FileMode = staged; // One that nobody has got.
					item.FileId = item.IndexId;
				}
			} else if (isThere && unknown != Unknown.None && reported == null) {
				item.IsIgnored = at!.IsEntryIgnored();
				item.IsUnknown = !item.IsIgnored;
				item.FileMode = file;
				if (IsModule(file))
					item = new(path + "/") { FileMode = file, IsIgnored = item.IsIgnored, IsUnknown = item.IsUnknown };
			}
			if (item.IsUnknown || item.IsIgnored && hasIgnored || hasTree && item.IsStaged || hasFiles && item.IsChanged || item.IsIntent)
				items.Add(item);
		}
		if (fresh.Count > 0)
			UpdateIndex(of, fresh);
		return items;
	}

	/// <summary>What a look has found out about unchanged files is kept in the index, which makes the next one fast.</summary>
	static void UpdateIndex(Repository of, Dictionary<string, (ObjectId Id, Sharpen.Instant Time, long Length)> fresh)
	{
		DirCache index;
		try {
			index = of.LockDirCache();
		} catch (NGit.Errors.LockFailedException) {
			return;
		}
		try {
			foreach (DirCacheEntry entry in Entries(index)) {
				if (entry.GetStage() != 0 || !fresh.TryGetValue(entry.GetPathString(), out var known) || !known.Id.Equals((object)entry.GetObjectId()))
					continue;
				entry.SetLastModified(known.Time);
				entry.SetLength(known.Length);
			}
			index.Write();
			index.Commit();
		} finally {
			index.Unlock();
		}
	}

	/// <summary>The files of a folder that git does not know.</summary>
	static (bool HasUnknown, bool HasIgnored) AddUnknown(List<Item> items, WorkingTreeIterator folder, ObjectReader reader, PathList paths, Unknown unknown, bool hasIgnored, bool isIgnored)
	{
		string path = folder.GetEntryPathString();
		isIgnored |= folder.IsEntryIgnored();
		if (isIgnored && !hasIgnored)
			return default;
		bool isWhole = unknown == Unknown.Folders && (paths.IsAll || paths.Includes(path));
		List<Item> found = isWhole ? [] : items;
		(bool HasUnknown, bool HasIgnored) result = default;
		for (var at = (WorkingTreeIterator)folder.CreateSubtreeIterator(reader); !at.Eof(); at.Next(1)) {
			int mode = at.GetEntryRawMode();
			string name = at.GetEntryPathString();
			if (FileMode.TREE.Equals(mode)) {
				if (!paths.Reaches(name))
					continue;
				var (hasUnknownBelow, hasIgnoredBelow) = AddUnknown(found, at, reader, paths, unknown, hasIgnored, isIgnored);
				result.HasUnknown |= hasUnknownBelow;
				result.HasIgnored |= hasIgnoredBelow;
			} else if (paths.Includes(name)) {
				bool isFileIgnored = isIgnored || at.IsEntryIgnored();
				if (isFileIgnored ? hasIgnored : true)
					found.Add(new(IsModule(mode) ? name + "/" : name) { FileMode = mode, IsIgnored = isFileIgnored, IsUnknown = !isFileIgnored });
				result.HasUnknown |= !isFileIgnored;
				result.HasIgnored |= isFileIgnored;
			}
			if (isWhole && result.HasUnknown && !hasIgnored)
				break;
		}
		if (isWhole && result.HasUnknown) {
			items.Add(new(path + "/") { FileMode = FileMode.TREE.GetBits(), IsUnknown = true });
			items.AddRange(found.Where(item => item.IsIgnored));
		} else if (isWhole && result.HasIgnored && hasIgnored)
			items.Add(new(path + "/") { FileMode = FileMode.TREE.GetBits(), IsIgnored = true });
		return result;
	}

	void LookAtSubmodule(Repository of, Item item)
	{
		item.HasCommit = !item.FileId.Equals((object)item.IndexId);
		var builder = (FileRepositoryBuilder)new FileRepositoryBuilder().SetWorkTree(new Sharpen.File(of.GetWorkTree(), item.Path)).SetMustExist(true);
		using Repository inside = builder.Build();
		ObjectId? head = inside.Resolve("HEAD^{tree}");
		foreach (Item found in Scan(inside, head, true, true, null, Unknown.Folders)) {
			item.HasUnknown |= found.IsUnknown || found.HasUnknown;
			item.HasChanges |= found.Sides != null || found.IsStaged || found.FileMode != found.IndexMode && !found.IsUnknown || !found.IsUnknown && !found.FileId.Equals((object)found.IndexId) || found.HasChanges;
		}
	}

	static IEnumerable<DirCacheEntry> Entries(DirCache index) => Enumerable.Range(0, index.GetEntryCount()).Select(index.GetEntry);

	// ---- Differences

	static readonly ObjectId none = ObjectId.ZeroId();

	/// <summary>Between two trees; null has nothing.</summary>
	List<Delta> CompareTrees(ObjectId? before, ObjectId? after, PathList? paths = null)
	{
		paths ??= PathList.All;
		var found = new List<Delta>();
		using var walk = new TreeWalk(repository);
		foreach (ObjectId? tree in (ObjectId?[])[before, after])
			walk.AddTree(tree == null ? new EmptyTreeIterator() : new CanonicalTreeParser(null, walk.GetObjectReader(), tree));
		walk.SetFilter(NGit.Treewalk.Filter.TreeFilter.ANY_DIFF);
		while (walk.Next()) {
			string path = walk.GetPathString();
			if (walk.IsSubtree()) {
				if (paths.Reaches(path))
					walk.EnterSubtree();
			} else if (paths.Includes(path))
				found.Add(Delta.Of(new(path, walk.GetRawMode(0), walk.GetObjectId(0)), new(path, walk.GetRawMode(1), walk.GetObjectId(1))));
		}
		return found;
	}

	/// <summary>Between a tree and the index; null has nothing.</summary>
	List<Delta> CompareIndex(ObjectId? before, PathList paths) =>
		[.. Scan(repository, before, true, false, paths).Where(item => item.Sides != null || item.IsStaged).Select(item => item.Sides != null ? InConflict(item)
			: Delta.Of(new(item.Path, item.HeadMode, item.HeadId), new(item.Path, item.IndexMode, item.IndexId)))];

	/// <summary>Between the index, or a tree, and the files that git knows.</summary>
	List<Delta> CompareFiles(ObjectId? before, bool hasBefore, PathList paths)
	{
		var found = new List<Delta>();
		foreach (Item item in Scan(repository, before, hasBefore, true, paths)) {
			if (item.Sides != null && !hasBefore) {
				found.Add(InConflict(item));
				continue;
			}
			Side old = hasBefore ? new(item.Path, item.HeadMode, item.HeadId) : item.IsIntent ? new(item.Path, 0, none) : new(item.Path, item.IndexMode, item.IndexId);
			var file = new Side(item.Path, item.IndexMode == 0 && item.Sides == null ? 0 : item.FileMode, item.FileId, isFile: true) { IsDirty = item.HasChanges };
			if (old.Mode != file.Mode || !old.Id.Equals((object)file.Id) || file.IsDirty)
				found.Add(Delta.Of(old, file));
		}
		return found;
	}

	static Delta InConflict(Item item) => new('U', new(item.Path, 0, none), new(item.Path, 0, none));

	byte[] ContentOf(Side side) => side.Content ??= side.Mode == 0 ? [] : IsModule(side.Mode) ? System.Text.Encoding.UTF8.GetBytes($"Subproject commit {side.Id.Name()}{(side.IsDirty ? "-dirty" : "")}\n")
		: side.IsFile ? ReadWorkingFile(side.Path) : ReadBlob(side.Id);

	/// <summary>A file with the line ends that the repository gets.</summary>
	byte[] ReadWorkingFile(string path) => WithWorkingFile(path, at => {
		using var bytes = new MemoryStream();
		Sharpen.InputStream from = at.OpenEntryStream();
		try {
			from.TransferTo(new Sharpen.NetOutputStream(bytes));
		} finally {
			from.Close();
		}
		return bytes.ToArray();
	}) ?? throw Fail(128, $"fatal: cannot read '{path}'");

	/// <summary>Gives the default if there is no such file, or if it is a folder.</summary>
	T? WithWorkingFile<T>(string path, Func<WorkingTreeIterator, T> work)
	{
		using var walk = new TreeWalk(repository);
		var files = new FileTreeIterator(repository);
		walk.AddTree(files);
		files.SetDirCacheIterator(walk, walk.AddTree(new DirCacheIterator(repository.ReadDirCache())));
		walk.SetFilter(NGit.Treewalk.Filter.PathFilter.Create(path));
		while (walk.Next()) {
			if (walk.GetTree<WorkingTreeIterator>(0, typeof(WorkingTreeIterator)) is not { } at)
				continue;
			if (walk.GetPathString() == path && !FileMode.TREE.Equals(walk.GetRawMode(0)))
				return work(at);
			if (walk.IsSubtree())
				walk.EnterSubtree();
		}
		return default;
	}

	/// <summary>Puts a file that was deleted and one that was added together, if they are alike.</summary>
	List<Delta> FindRenames(List<Delta> deltas)
	{
		var sources = deltas.Where(delta => delta.Kind == 'D' && !IsModule(delta.Old.Mode)).ToDictionary(delta => delta.Old.Path);
		var targets = deltas.Where(delta => delta.Kind == 'A' && !IsModule(delta.New.Mode)).ToDictionary(delta => delta.New.Path);
		if (sources.Count == 0 || targets.Count == 0)
			return deltas;
		using ObjectReader reader = repository.NewObjectReader();
		var detector = new NGit.Diff.RenameDetector(reader, repository.GetConfig().Get<NGit.Diff.DiffConfig>(NGit.Diff.DiffConfig.KEY));
		foreach (Delta delta in sources.Values)
			detector.Add(new Entry(delta));
		foreach (Delta delta in targets.Values)
			detector.Add(new Entry(delta));
		var pair = new NGit.Diff.ContentSource.Pair(new Contents(path => ContentOf(sources[path].Old)), new Contents(path => ContentOf(targets[path].New)));
		var renamed = new Dictionary<string, Delta>();
		foreach (NGit.Diff.DiffEntry entry in detector.Compute(pair, NullProgressMonitor.INSTANCE)) {
			if (entry.GetChangeType() == NGit.Diff.DiffEntry.ChangeType.RENAME && sources.Remove(entry.GetOldPath(), out Delta? source))
				renamed[entry.GetNewPath()] = new('R', source.Old, targets[entry.GetNewPath()].New, entry.GetScore());
		}
		return [.. deltas.Where(delta => delta.Kind != 'D' || IsModule(delta.Old.Mode) || sources.ContainsKey(delta.Old.Path))
			.Select(delta => delta.Kind == 'A' && renamed.TryGetValue(delta.New.Path, out Delta? found) ? found : delta)];
	}

	sealed class Entry : NGit.Diff.DiffEntry
	{
		public Entry(Delta delta)
		{
			bool isAdded = delta.Kind == 'A';
			oldPath = isAdded ? DEV_NULL : delta.Old.Path;
			newPath = isAdded ? delta.New.Path : DEV_NULL;
			oldMode = NGit.FileMode.FromBits(delta.Old.Mode);
			newMode = NGit.FileMode.FromBits(delta.New.Mode);
			oldId = AbbreviatedObjectId.FromObjectId(delta.Old.Id);
			newId = AbbreviatedObjectId.FromObjectId(delta.New.Id);
			changeType = isAdded ? ChangeType.ADD : ChangeType.DELETE;
		}
	}

	sealed class Contents(Func<string, byte[]> read) : NGit.Diff.ContentSource
	{
		public override long Size(string path, ObjectId id) => read(path).Length;
		public override ObjectLoader Open(string path, ObjectId id) => new ObjectLoader.SmallObject(Constants.OBJ_BLOB, read(path));
	}
}
