using NGit;
using NGit.Internal.Submodule;
using NGit.Revwalk;
using NGit.Storage.File;
using NGit.Submodule;
using NGit.Transport;

namespace LeXtudio.EmbeddedGit;

/// <summary>The commands that work with other repositories.</summary>
partial class Command
{
	/// <summary>"https://host/path.git" of any form of an address, as the host makes all requests. A folder stays as it is.</summary>
	static string ToAddress(string url)
	{
		if (url.StartsWith("file://") || !url.Contains("://") && (Path.IsPathRooted(url) || url.StartsWith('.')))
			return url;
		int scheme = url.IndexOf("://", StringComparison.Ordinal);
		string rest = scheme < 0 ? url : url[(scheme + 3)..];
		if (rest.IndexOfAny(['@', '/']) is var at and >= 0 && rest[at] == '@')
			rest = rest[(at + 1)..]; // Whoever the host signs in.
		if (scheme < 0 && rest.IndexOf(':') is var colon and >= 0) // git@host:path
			rest = $"{rest[..colon]}/{rest[(colon + 1)..].TrimStart('/')}";
		else if (scheme >= 0 && url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase))
			rest = System.Text.RegularExpressions.Regex.Replace(rest, @"^([^/:]+):\d+", "$1"); // That port is not for HTTPS.
		string host = rest.Split('/', ':')[0];
		bool isPlain = url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && (host == "127.0.0.1" || host.Equals("localhost", StringComparison.OrdinalIgnoreCase));
		rest = rest.TrimEnd('/');
		return $"{(isPlain ? "http" : "https")}://{rest}{(rest.EndsWith(".git") ? "" : ".git")}";
	}

	RemoteConfig FindRemote(string name)
	{
		var remote = new RemoteConfig(repository.GetConfig(), name);
		return remote.GetURIs().Size() > 0 ? remote : throw Fail(128, $"fatal: '{name}' does not appear to be a git repository");
	}

	string UrlOf(RemoteConfig remote, bool isPush = false) =>
		(isPush ? repository.GetConfig().GetString("remote", remote.GetName(), "pushurl") : null) ?? repository.GetConfig().GetString("remote", remote.GetName(), "url") ?? remote.GetURIs().Get(0).ToString();

	Transport Open(RemoteConfig remote, bool isPush = false)
	{
		URIish uri = (isPush && remote.GetPushURIs().Size() > 0 ? remote.GetPushURIs() : remote.GetURIs()).Get(0);
		Transport transport = Transport.Open(repository, new(ToAddress(uri.ToPrivateString())), remote.GetName());
		transport.ApplyConfig(remote);
		return transport;
	}

	/// <summary>The remote of the current branch, or "origin".</summary>
	string UsualRemote => HeadName is { } name && repository.GetConfig().GetString("branch", NameOfHead(name), "remote") is { } remote and not "." ? remote : "origin";

	/// <summary>With a setting that is only for this.</summary>
	T With<T>(string section, string name, string value, Func<T> work)
	{
		StoredConfig config = repository.GetConfig();
		config.SetString(section, null, name, value);
		try {
			return work();
		} finally {
			config.Clear();
			config.Load();
		}
	}

	// ---- fetch and pull

	/// <summary>Gives 1 if the remote has other commits for tags that are here: these stay where they are.</summary>
	int Fetch(RemoteConfig remote, string[] references, TagOpt? tags = null, bool prune = false, bool force = false, int depth = 0, Action<FetchResult>? use = null)
	{
		progressName = progressName == "" ? remote.GetName() : progressName;
		using Transport transport = Open(remote);
		var specs = references.Length == 0 ? [.. remote.GetFetchRefSpecs()] : references.Select(text => new RefSpec(text)).ToList();
		if (specs.Any(spec => spec.GetSource() is { } source && !source.StartsWith("refs/") && source != "HEAD" && !ObjectId.IsId(source))) {
			var known = ListRefs(remote).Select(reference => reference.GetName()).ToHashSet();
			specs = [.. specs.Select(spec => {
				string source = spec.GetSource();
				if (source.StartsWith("refs/") || source == "HEAD" || ObjectId.IsId(source))
					return spec;
				string full = known.Contains("refs/heads/" + source) ? "refs/heads/" + source : known.Contains("refs/tags/" + source) ? "refs/tags/" + source : throw Fail(128, $"fatal: couldn't find remote ref {source}");
				spec = spec.SetSource(full);
				return spec.GetDestination() is { } to && !to.StartsWith("refs/") ? spec.SetDestination((full.StartsWith("refs/tags/") ? "refs/tags/" : "refs/heads/") + to) : spec;
			})];
		}
		// What is usually kept of a branch changes too.
		foreach (RefSpec spec in specs.Where(spec => spec.GetDestination() == null).ToArray())
			specs.AddRange(remote.GetFetchRefSpecs().Where(usual => usual.IsWildcard() && !usual.IsNegative() && usual.MatchSource(spec.GetSource())).Select(usual => usual.ExpandFromSource(spec.GetSource())));
		if (force)
			specs = [.. specs.Select(spec => spec.SetForceUpdate(true))];
		if (tags == TagOpt.FETCH_TAGS) {
			specs.Add(new RefSpec("refs/tags/*:refs/tags/*").SetForceUpdate(force));
			tags = TagOpt.NO_TAGS;
		}
		if (tags != null)
			transport.SetTagOpt(tags);
		transport.SetRemoveDeletedRefs(prune || repository.GetConfig().GetBoolean("fetch", "prune", false));
		if (depth > 0)
			transport.SetDepth(depth);
		bool mayMoveTags = force || references.Any(text => text.StartsWith('+'));
		var before = References("refs/tags/").ToDictionary(tag => tag.GetName(), tag => tag.GetObjectId());
		FetchResult result = With("fetch", "autogc", "false", () => transport.Fetch(new Monitor(this), Sharpen.Arrays.AsList(specs.ToArray())));
		if (use != null) {
			use(result);
			return 0;
		}
		int code = 0;
		bool hasHeader = false;
		foreach (TrackingRefUpdate update in result.GetTrackingRefUpdates()) {
			if (update.GetResult() == RefUpdate.Result.NO_CHANGE || update.GetResult() == RefUpdate.Result.NOT_ATTEMPTED)
				continue;
			string name = update.GetLocalName(), shown = name.StartsWith("refs/remotes/") ? name[13..] : name.StartsWith("refs/tags/") ? name[10..] : name;
			bool isTag = name.StartsWith("refs/tags/"), isNew = IsZero(update.GetOldObjectId()), isGone = IsZero(update.GetNewObjectId()), isRejected = update.GetResult() == RefUpdate.Result.REJECTED;
			if (!hasHeader)
				Note($"From {UrlOf(remote)}\n");
			hasHeader = true;
			if (isTag && !isNew && !isGone) {
				if (mayMoveTags) {
					Note($" t {"[tag update]",-18} {shown} -> {shown}\n");
					continue;
				}
				if (!isRejected)
					SetReference(name, before[name], "");
				SayError($" ! {"[rejected]",-18} {shown} -> {shown}  (would clobber existing tag)\n");
				code = 1;
			} else if (isRejected) {
				SayError($" ! {"[rejected]",-18} {shown}  (non-fast-forward)\n");
				code = 1;
			} else if (isNew)
				Note(isTag ? $" * {"[new tag]",-18} {shown} -> {shown}\n" : $" * {"[new]",-18} {shown}\n");
			else if (isGone)
				Note($" - {"[deleted]",-18} {shown}\n");
			else
				Note($"   {Short(update.GetOldObjectId())}..{Short(update.GetNewObjectId())}   {shown}\n");
		}
		return code;
	}

	/// <summary>What a remote has.</summary>
	List<Ref> ListRefs(RemoteConfig remote, bool isPush = false)
	{
		using Transport transport = Open(remote, isPush);
		NGit.Transport.Connection connection = isPush ? transport.OpenPush() : transport.OpenFetch();
		try {
			return [.. connection.GetRefs().OrderBy(reference => reference.GetName(), StringComparer.Ordinal)];
		} finally {
			connection.Close();
		}
	}

	int Fetch(Arguments arguments)
	{
		bool all = arguments.Flag("--all"), prune = arguments.Flag("-p", "--prune"), force = arguments.Flag("-f", "--force"), hasTags = arguments.Flag("-t", "--tags"), hasNone = arguments.Flag("-n", "--no-tags");
		TagOpt? tags = hasTags ? TagOpt.FETCH_TAGS : hasNone ? TagOpt.NO_TAGS : null;
		arguments.End();
		if (!all)
			return Fetch(FindRemote(arguments.Count > 0 ? arguments[0] : UsualRemote), [.. arguments.From(1)], tags, prune, force);
		int code = 0;
		foreach (string name in repository.GetConfig().GetSubsections("remote")) {
			progressName = "";
			code |= Fetch(FindRemote(name), [], tags, prune, force);
		}
		return code;
	}

	int Pull(Arguments arguments)
	{
		bool onlyForward = arguments.Flag("--ff-only");
		arguments.Flag("--no-edit", "--ff");
		string? rebase = arguments.TakeFirst(option => option is "-r" or "--rebase" or "--no-rebase" || option.StartsWith("--rebase="));
		bool? stashes = arguments.Flag("--autostash") ? true : arguments.Flag("--no-autostash") ? false : null;
		arguments.End();
		string? head = HeadName;
		if (head == null && arguments.Count < 2)
			throw Fail(1, "You are not currently on a branch.\nPlease specify which branch you want to merge with: git pull <remote> <branch>");
		StoredConfig config = repository.GetConfig();
		string how = rebase switch {
			"-r" or "--rebase" => "true", "--no-rebase" => "false", { } option => option[9..],
			_ => onlyForward ? "false" : (head == null ? null : config.GetString("branch", NameOfHead(head), "rebase")) ?? config.GetString("pull", null, "rebase") ?? "false",
		};
		bool isRebase = how.ToLowerInvariant() switch {
			"true" or "yes" or "on" or "1" or "" => true, "false" or "no" or "off" or "0" => false, _ => throw Fail(1, $"error: the built-in git cannot do this: it has no rebase with '{how}'."),
		};
		bool isStashing = stashes ?? config.GetBoolean("rebase", "autostash", false);
		if (isRebase && IsRebasing)
			throw Fail(128, "fatal: a rebase is in progress. End it with git rebase --continue or --abort.");
		if (isRebase && FindHead() != null && !isStashing && HasChanges("pull with rebase"))
			return 128;
		RemoteConfig remote = FindRemote(arguments.Count > 0 ? arguments[0] : UsualRemote);
		Fetch(remote, []);
		string prefix = $"refs/remotes/{remote.GetName()}/";
		string name;
		if (arguments.Count > 1) {
			name = prefix + arguments[1];
			if (FindRef(name) == null)
				throw Fail(1, $"fatal: couldn't find remote ref {arguments[1]}");
		} else
			name = FindUpstream(head!) is var (upstream, id) && id != null ? upstream : throw Fail(1, "There is no tracking information for the current branch.\nPlease specify which branch you want to merge with: git pull <remote> <branch>");
		RevCommit theirs = ParseCommit(FindRef(name)!.GetObjectId());
		if (isRebase && FindHead() is { } ours && !IsMerged(ours, theirs))
			return Rebase(FindFork(name, ours) ?? theirs, theirs, theirs.Name(), null, isStashing, "pull --rebase");
		string branch = name.StartsWith(prefix) ? name[prefix.Length..] : Shorten(name);
		return Merge(theirs, theirs.Name(), $"Merge branch '{branch}' of {UrlOf(remote)}", onlyForward ? MergeKind.OnlyForward : MergeKind.Usual, "pull");
	}

	// ---- push

	/// <summary>One branch or tag that is to be sent.</summary>
	sealed record Parcel(string Shown, string Target, RemoteRefUpdate Update, bool IsTag, bool IsForced);

	string? TrackingOf(RemoteConfig remote, string reference) =>
		remote.GetFetchRefSpecs().FirstOrDefault(spec => !spec.IsNegative() && spec.GetDestination() != null && spec.MatchSource(reference)) is { } spec ? (spec.IsWildcard() ? spec.ExpandFromSource(reference) : spec).GetDestination() : null;

	Parcel PackTag(string name, bool force)
	{
		string full = "refs/tags/" + name;
		ObjectId id = FindRef(full)!.GetObjectId();
		return new(name, name, new(repository, full, id, full, force, null, force ? null : ObjectId.ZeroId()), true, force);
	}

	Parcel Pack(RemoteConfig remote, string? given, bool force, bool isCareful, bool track)
	{
		string failure = $"\nerror: failed to push some refs to '{UrlOf(remote, true)}'";
		if (given?.StartsWith('+') == true) {
			force = true;
			given = given[1..];
		}
		bool isFull = given?.StartsWith("refs/tags/") == true;
		string tag = given == null ? "" : isFull ? given[10..] : given;
		if (tag != "" && !tag.Contains(':') && FindRef("refs/tags/" + tag) != null)
			return !isFull && FindBranch(tag) != null ? throw Fail(1, $"error: src refspec {tag} matches more than one{failure}") : PackTag(tag, force);
		if (isFull)
			throw Fail(1, $"error: src refspec {given} does not match any{failure}");

		string? target = given?.IndexOf(':') is >= 0 and { } colon ? given[(colon + 1)..] : null, source = target == null ? given : given![..^(target.Length + 1)];
		source = source == null || source == "HEAD" ? null : NameOfHead(source);
		string? head = HeadName;
		ObjectId id;
		if (source == null) {
			id = FindHead() ?? throw Fail(1, "error: there is no commit yet to push");
			if (head == null && target == null)
				throw Fail(128, "fatal: You are not currently on a branch.");
			source = head == null ? "HEAD" : NameOfHead(head);
		} else
			id = FindBranch(source)?.GetObjectId() ?? throw Fail(1, $"error: src refspec {source} does not match any branch");
		if (target == null && given == null) {
			StoredConfig config = repository.GetConfig();
			if (config.GetString("branch", source, "remote") == remote.GetName() && config.GetString("branch", source, "merge") is { } merge)
				target = merge;
			else if (!track)
				throw Fail(128, $"fatal: The current branch {source} has no upstream branch.\nTo push the current branch and set the remote as upstream, use\n\n    git push --set-upstream origin {source}\n");
		}
		target = NameOfHead(target ?? source);
		string full = "refs/heads/" + target;
		string? tracking = TrackingOf(remote, full);
		ObjectId? expected = isCareful && !force ? (tracking == null ? null : FindRef(tracking)?.GetObjectId()) ?? none : null;
		return new(source, target, new(repository, source == "HEAD" ? "HEAD" : "refs/heads/" + source, id, full, force || isCareful, tracking, expected), false, force || isCareful);
	}

	Parcel PackNothing(RemoteConfig remote, string name, List<Ref> known)
	{
		string failure = $"\nerror: failed to push some refs to '{UrlOf(remote, true)}'";
		string[] found = [.. ((string[])["refs/heads/" + name, "refs/tags/" + name, .. name.StartsWith("refs/") ? [name] : Array.Empty<string>()]).Where(full => known.Any(reference => reference.GetName() == full))];
		return found.Length switch {
			0 => throw Fail(1, $"error: unable to delete '{name}': remote ref does not exist{failure}"),
			1 => new("", name, new(repository, (string)null!, found[0], true, TrackingOf(remote, found[0]), null), found[0].StartsWith("refs/tags/"), false),
			_ => throw Fail(1, $"error: dst refspec {name} matches more than one{failure}"),
		};
	}

	int Push(Arguments arguments)
	{
		bool isCareful = arguments.Flag("--force-with-lease"), force = arguments.Flag("-f", "--force"), track = arguments.Flag("-u", "--set-upstream"), isDelete = arguments.Flag("-d", "--delete"), hasTags = arguments.Flag("--tags");
		arguments.End();
		if (isDelete && arguments.Count < 2)
			throw Fail(129, "usage: git push [-u] [--force | --force-with-lease] [--delete] [--tags] [<remote> [<branch or tag>...]]");
		RemoteConfig remote = FindRemote(arguments.Count > 0 ? arguments[0] : UsualRemote);
		progressName = remote.GetName();
		string url = UrlOf(remote, true);
		var parcels = new List<Parcel>();
		List<Ref>? known = null;
		foreach (string given in arguments.From(1)) {
			if (isDelete || given.Length > 1 && given[0] == ':')
				parcels.Add(PackNothing(remote, given.TrimStart(':'), known ??= ListRefs(remote, isPush: true)));
			else
				parcels.Add(Pack(remote, given, force, isCareful, track));
		}
		if (arguments.Count < 2 && !hasTags)
			parcels.Add(Pack(remote, null, force, isCareful, track));
		if (hasTags)
			parcels.AddRange(References("refs/tags/").Select(tag => tag.GetName()).Where(name => parcels.All(parcel => parcel.Update.GetRemoteName() != name)).Select(name => PackTag(name[10..], force)));
		if (parcels.Count == 0) {
			Note("Everything up-to-date\n");
			return 0;
		}
		using (Transport transport = Open(remote, isPush: true)) {
			PushResult result = transport.Push(new Monitor(this), Sharpen.Arrays.AsList(parcels.Select(parcel => parcel.Update).ToArray()));
			foreach (string line in LinesOf(result.GetMessages() ?? "").Where(line => line != ""))
				SayError($"remote: {line}\n");
		}

		var lines = new List<string>();
		var reasons = new SortedSet<string>();
		foreach (Parcel parcel in parcels) {
			RemoteRefUpdate update = parcel.Update;
			RemoteRefUpdate.Status status = update.GetStatus();
			string names = $"{parcel.Shown} -> {parcel.Target}";
			ObjectId? old = update.GetExpectedOldObjectId();
			if (status == RemoteRefUpdate.Status.OK && update.IsDelete())
				lines.Add($" - [deleted]         {parcel.Target}\n");
			else if (status == RemoteRefUpdate.Status.OK && IsZero(old))
				lines.Add($" * {(parcel.IsTag ? "[new tag]        " : "[new branch]     ")} {names}\n");
			else if (status == RemoteRefUpdate.Status.OK)
				lines.Add(update.IsFastForward() && !parcel.IsTag ? $"   {Short(old!)}..{Short(update.GetNewObjectId())}  {names}\n" : $" + {Short(old!)}...{Short(update.GetNewObjectId())} {names} (forced update)\n");
			else if (status != RemoteRefUpdate.Status.UP_TO_DATE) {
				string why = status == RemoteRefUpdate.Status.REJECTED_NONFASTFORWARD ? "fetch first" : status == RemoteRefUpdate.Status.REJECTED_REMOTE_CHANGED ? parcel.IsTag ? "already exists" : "stale info" : update.GetMessage() ?? status.ToString()!;
				lines.Add(why is "fetch first" or "already exists" or "stale info" ? $" ! [rejected]        {names} ({why})\n" : $" ! [remote rejected] {names} ({why})\n");
				reasons.Add(why);
			}
		}
		if (lines.Count == 0)
			Note("Everything up-to-date\n");
		else if (reasons.Count > 0)
			SayError($"To {url}\n{string.Concat(lines)}");
		else
			Note($"To {url}\n{string.Concat(lines)}");
		if (track) {
			foreach (Parcel parcel in parcels.Where(parcel => !parcel.IsTag && !parcel.Update.IsDelete() && parcel.Shown != "HEAD" && (parcel.Update.GetStatus() == RemoteRefUpdate.Status.OK || parcel.Update.GetStatus() == RemoteRefUpdate.Status.UP_TO_DATE))) {
				SetUpstream(parcel.Shown, remote.GetName(), parcel.Target);
				Say($"branch '{parcel.Shown}' set up to track '{remote.GetName()}/{parcel.Target}'.\n");
			}
		}
		if (reasons.Count == 0)
			return 0;
		SayError(reasons.Contains("fetch first") ? "error: the remote has commits that you do not have.\nhint: git pull gets them. Then push again.\n"
			: $"error: failed to push some refs to '{url}'\n{(reasons.Contains("already exists") ? "hint: Updates were rejected because the tag already exists in the remote.\n" : "")}");
		return 1;
	}

	// ---- remote

	void AddRemote(string name, string url)
	{
		StoredConfig config = repository.GetConfig();
		config.SetString("remote", name, "url", url);
		config.SetString("remote", name, "fetch", $"+refs/heads/*:refs/remotes/{name}/*");
		config.Save();
	}

	int Remote(Arguments arguments)
	{
		bool verbose = arguments.Flag("-v");
		arguments.End();
		StoredConfig config = repository.GetConfig();
		if (arguments.Count == 0) {
			foreach (string name in config.GetSubsections("remote").Order(StringComparer.Ordinal)) {
				RemoteConfig remote = FindRemote(name);
				Say(verbose ? $"{name}\t{UrlOf(remote)} (fetch)\n{name}\t{UrlOf(remote, true)} (push)\n" : name + "\n");
			}
			return 0;
		}
		switch ((arguments[0], arguments.Count)) {
		case ("add", 3):
			if (!NGit.Repository.IsValidRefName($"refs/remotes/{arguments[1]}/test"))
				throw Fail(128, $"fatal: '{arguments[1]}' is not a valid remote name");
			if (config.GetSubsections("remote").Contains(arguments[1]))
				throw Fail(3, $"error: remote {arguments[1]} already exists.");
			AddRemote(arguments[1], arguments[2]);
			return 0;
		case ("set-url", 3):
			FindRemote(arguments[1]);
			config.SetString("remote", arguments[1], "url", arguments[2]);
			config.Save();
			return 0;
		case ("get-url", 2):
			Say(UrlOf(FindRemote(arguments[1])) + "\n");
			return 0;
		case ("remove" or "rm", 2):
			FindRemote(arguments[1]);
			foreach (string branch in config.GetSubsections("branch").Where(branch => config.GetString("branch", branch, "remote") == arguments[1]).ToArray()) {
				config.Unset("branch", branch, "remote");
				config.Unset("branch", branch, "merge");
			}
			config.UnsetSection("remote", arguments[1]);
			config.Save();
			foreach (Ref reference in References($"refs/remotes/{arguments[1]}/").OrderBy(reference => reference.IsSymbolic() ? 0 : 1).ToArray()) {
				RefUpdate update = repository.UpdateRef(reference.GetName(), true); // Of a symbolic one only itself.
				update.SetForceUpdate(true);
				Check(update.Delete(), reference.GetName());
			}
			return 0;
		}
		throw Fail(129, "usage: git remote [-v]\n   or: git remote add <name> <address>\n   or: git remote remove <name>\n   or: git remote set-url <name> <address>");
	}

	int LsRemote(Arguments arguments)
	{
		bool tags = arguments.Flag("--tags", "-t"), branches = arguments.Flag("--heads", "--branches");
		arguments.End();
		if (arguments.Count > 1)
			throw Fail(129, "usage: git ls-remote [--tags] [--heads] [<remote>]");
		string name = arguments.Count > 0 ? arguments[0] : UsualRemote;
		RemoteConfig remote;
		if (name.Contains("://")) {
			remote = new(new Config(), name);
			remote.AddURI(new(name));
		} else
			remote = FindRemote(name);
		foreach (Ref reference in ListRefs(remote)) {
			string full = reference.GetName();
			if ((tags || branches) && !(tags && full.StartsWith("refs/tags/")) && !(branches && full.StartsWith("refs/heads/")))
				continue;
			Say($"{reference.GetObjectId().Name()}\t{full}\n");
			if (reference.GetPeeledObjectId() is { } peeled)
				Say($"{peeled.Name()}\t{full}^{{}}\n");
		}
		return 0;
	}

	// ---- clone

	int Clone(Arguments arguments)
	{
		bool isRecursive = arguments.Flag("--recurse-submodules", "--recursive");
		string? branch = arguments.Value("-b", "--branch"), depth = arguments.Value("--depth");
		arguments.End();
		if (arguments.Count is < 1 or > 2)
			throw Fail(129, "usage: git clone [--recurse-submodules] [-b <branch>] [--depth <number>] <address> [<folder>]");
		int commits = 0;
		if (depth != null && (!int.TryParse(depth, out commits) || commits < 1))
			throw Fail(128, $"fatal: depth {depth} is not a positive number");
		string address = arguments[0], name = address.TrimEnd('/');
		name = name[(name.LastIndexOfAny(['/', ':']) + 1)..];
		if (name.Length > 4 && name.EndsWith(".git"))
			name = name[..^4];
		if (Directory.Exists(ToFullPath(address)))
			address = ToFullPath(address);
		string folder = arguments.Count > 1 ? arguments[1] : name, path = ToFullPath(folder);
		if (File.Exists(path) || Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any())
			throw Fail(128, $"fatal: destination path '{folder}' already exists and is not an empty directory.");
		progressName = name;
		Note($"Cloning into '{folder}'...\n");
		bool wasThere = Directory.Exists(path);
		try {
			CreateRepository(path, "main");
			AddRemote("origin", address);
			FillClone(address, branch, commits);
		} catch {
			Close();
			foreach (string entry in Directory.Exists(path) ? Directory.GetFileSystemEntries(path) : [])
				DeleteAll(entry);
			if (!wasThere && Directory.Exists(path))
				Directory.Delete(path);
			throw;
		}
		return isRecursive ? UpdateSubmodules([], true, true) > 0 ? 1 : 0 : 0;
	}

	/// <summary>Git's objects are read-only, which Windows takes seriously.</summary>
	static void DeleteAll(string path)
	{
		if (!Directory.Exists(path) || new DirectoryInfo(path).LinkTarget != null) {
			if (OperatingSystem.IsWindows())
				File.SetAttributes(path, FileAttributes.Normal);
			File.Delete(path);
			return;
		}
		foreach (string entry in Directory.GetFileSystemEntries(path))
			DeleteAll(entry);
		Directory.Delete(path);
	}

	void FillClone(string address, string? wanted, int depth)
	{
		string message = $"clone: from {address}";
		var there = new Dictionary<string, Ref>();
		Fetch(FindRemote("origin"), [], depth > 0 ? TagOpt.AUTO_FOLLOW : TagOpt.FETCH_TAGS, depth: depth, use: result => {
			foreach (Ref reference in result.GetAdvertisedRefs())
				there[reference.GetName()] = reference;
		});
		string? main = null;
		if (there.GetValueOrDefault("HEAD") is { } head) {
			main = head.IsSymbolic() ? head.GetTarget().GetName() : ((string[])["refs/heads/main", "refs/heads/master", .. there.Keys.Where(name => name.StartsWith("refs/heads/")).Order(StringComparer.Ordinal)])
				.FirstOrDefault(name => there.TryGetValue(name, out Ref? branch) && branch.GetObjectId().Equals((object)head.GetObjectId()));
			if (main != null && there.ContainsKey(main))
				repository.UpdateRef("refs/remotes/origin/HEAD").Link("refs/remotes/origin/" + NameOfHead(main));
		}
		if (wanted != null) {
			if (there.ContainsKey("refs/heads/" + wanted))
				main = "refs/heads/" + wanted;
			else if (FindRef("refs/tags/" + wanted) != null) {
				RevCommit tagged = FindCommit("refs/tags/" + wanted);
				CheckOut(null, tagged.GetTree(), "fatal: unable to checkout working tree");
				SetReference("HEAD", tagged, message, detaches: true);
				Note($"Note: switching to '{wanted}'.\n");
				return;
			} else
				throw Fail(128, $"fatal: Remote branch {wanted} not found in upstream origin");
		}
		if (there.Count == 0 || main != null && !there.ContainsKey(main)) {
			if (main != null)
				repository.UpdateRef("HEAD").Link(main);
			SayError("warning: You appear to have cloned an empty repository.\n");
			return;
		}
		if (main == null) { // It is at a commit of no branch.
			if (there.GetValueOrDefault("HEAD") is not { } alone || !repository.GetObjectDatabase().Has(alone.GetObjectId())) {
				SayError("warning: remote HEAD refers to nonexistent ref, unable to checkout\n");
				return;
			}
			CheckOut(null, ParseCommit(alone.GetObjectId()).GetTree(), "fatal: unable to checkout working tree");
			SetReference("HEAD", alone.GetObjectId(), message, detaches: true);
			return;
		}
		string branch = NameOfHead(main);
		RevCommit commit = ParseCommit(there[main].GetObjectId());
		CheckOut(null, commit.GetTree(), "fatal: unable to checkout working tree");
		repository.UpdateRef("HEAD").Link(main);
		SetReference("HEAD", commit, message);
		SetUpstream(branch, "origin", branch);
	}

	// ---- Submodules

	/// <summary>Gives the count of those that failed. No names are all.</summary>
	int UpdateSubmodules(string[] names, bool addsNew, bool isRecursive)
	{
		int failed = 0;
		using SubmoduleWalk walk = SubmoduleWalk.ForIndex(repository);
		while (walk.Next()) {
			string path = walk.GetPath(), name = walk.GetModuleName() ?? path;
			if (names.Length > 0 && !names.Contains(name) && !names.Contains(path))
				continue;
			ObjectId wanted = walk.GetObjectId().ToObjectId();
			string? url = walk.GetConfigUrl();
			if (url == null && !addsNew)
				continue; // Nobody has asked for it.
			using var inside = new Command(run, host, root + path) { isQuiet = true, progressName = name };
			try {
				if (url == null) {
					SubmoduleValidator.AssertValidSubmoduleName(name);
					SubmoduleValidator.AssertValidSubmodulePath(path);
					url = SubmoduleWalk.GetSubmoduleRemoteUrl(repository, walk.GetModulesUrl() ?? throw Fail(128, $"no url found for submodule path '{path}' in .gitmodules"));
					StoredConfig config = repository.GetConfig();
					config.SetBoolean("submodule", name, "active", true);
					config.SetString("submodule", name, "url", url);
					config.Save();
				}
				inside.TakeSubmodule(url, wanted, Path.Combine(repository.GetDirectory().GetPath(), "modules", name));
			} catch (Exception e) when (e is not OperationCanceledException && !run.IsCancelled) { // The rest is still of use, for instance without a private submodule.
				SayError($"error: submodule '{name}' from {url}: {(FindReason(e)?.Message ?? TextOf(e)).Replace("fatal: ", "")}\n");
				failed++;
				continue;
			}
			Say($"Submodule path '{path}': checked out '{wanted.Name()}'\n");
			if (isRecursive)
				failed += inside.UpdateSubmodules([], addsNew, true);
		}
		return failed;
	}

	/// <summary>Gets this commit into the folder, whose repository is inside of the one above.</summary>
	void TakeSubmodule(string url, ObjectId wanted, string gitFolder)
	{
		if (!Exists(folder + "/.git")) {
			bool isKnown = File.Exists(Path.Combine(gitFolder, "HEAD"));
			Directory.CreateDirectory(folder);
			// The addresses are relative, as the folder can move.
			File.WriteAllText(folder + "/.git", $"gitdir: {ToSlashes(Path.GetRelativePath(folder, gitFolder))}\n");
			if (!isKnown) {
				Directory.CreateDirectory(gitFolder);
				Repository made = ((FileRepositoryBuilder)new FileRepositoryBuilder().SetBare().SetGitDir(new Sharpen.File(gitFolder))).Build();
				made.Create(true);
				StoredConfig config = made.GetConfig();
				config.SetBoolean("core", null, "bare", false);
				config.SetString("core", null, "worktree", ToSlashes(Path.GetRelativePath(gitFolder, folder)));
				config.Save();
				made.Close();
			}
		}
		Use(((FileRepositoryBuilder)new FileRepositoryBuilder().SetWorkTree(new Sharpen.File(folder)).SetMustExist(true)).Build());
		if (!repository.GetConfig().GetSubsections("remote").Contains("origin"))
			AddRemote("origin", url);
		if (!repository.GetObjectDatabase().Has(wanted))
			Fetch(FindRemote("origin"), []);
		if (!repository.GetObjectDatabase().Has(wanted)) // The commit that is wanted need not be of a branch.
			Fetch(FindRemote("origin"), [wanted.Name()]);
		RevCommit commit = ParseCommit(wanted);
		RevCommit? head = FindHead();
		if (head != null && head.Equals((object)commit) && HeadName == null)
			return;
		CheckOutCommit(commit);
		MoveHead(null, commit, commit.Name());
	}

	int Submodule(Arguments arguments)
	{
		bool isRecursive = arguments.Flag("--recursive"), addsNew = arguments.Flag("--init");
		arguments.End();
		string action = arguments.Count > 0 ? arguments[0] : "status";
		if (action == "update")
			return UpdateSubmodules([.. arguments.From(1).Select(name => name.TrimEnd('/'))], addsNew, isRecursive) > 0 ? 1 : 0;
		if (action != "status")
			throw Fail(1, "error: git submodule has only status and update here");
		using SubmoduleWalk walk = SubmoduleWalk.ForIndex(repository);
		while (walk.Next()) {
			ObjectId? here = null;
			if (Exists(root + walk.GetPath() + "/.git")) {
				using Repository? inside = walk.GetRepository();
				here = inside?.Resolve("HEAD");
			}
			Say($"{(here == null ? '-' : here.Equals((object)walk.GetObjectId()) ? ' ' : '+')}{(here ?? walk.GetObjectId()).Name()} {walk.GetPath()}\n");
		}
		return 0;
	}
}
