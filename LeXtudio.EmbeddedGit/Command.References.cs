using System.Globalization;
using System.Text;
using NGit;
using NGit.Revwalk;

namespace LeXtudio.EmbeddedGit;

partial class Command
{
	/// <summary>The shortest name that means this reference and no other one.</summary>
	string Shorten(string name)
	{
		if (!name.StartsWith("refs/"))
			return name;
		string middle = name[5..];
		int slash = middle.IndexOf('/');
		if (slash < 0 || middle[..slash] is not ("heads" or "tags" or "remotes"))
			return middle;
		string last = middle[(slash + 1)..];
		foreach (string full in (string[])[last, "refs/" + last, "refs/tags/" + last, "refs/heads/" + last, "refs/remotes/" + last, $"refs/remotes/{last}/HEAD"]) {
			if (full != name && FindRef(full) != null)
				return middle;
		}
		return last;
	}

	/// <summary>The full name of what a branch follows, or null. The id is null if that is not there.</summary>
	(string Name, ObjectId? Id)? FindUpstream(string branch) =>
		branch.StartsWith("refs/heads/") && new BranchConfig(repository.GetConfig(), branch[11..]).GetTrackingBranch() is { } name ? (name, FindRef(name)?.GetObjectId()) : null;

	/// <summary>How many commits only the first one has, and only the second one.</summary>
	(int Ahead, int Behind) CountCommits(AnyObjectId one, AnyObjectId two)
	{
		return (Count(one, two), Count(two, one));

		int Count(AnyObjectId of, AnyObjectId without)
		{
			using var walk = new RevWalk(repository);
			walk.SetRetainBody(false);
			walk.MarkStart(walk.ParseCommit(of));
			walk.MarkUninteresting(walk.ParseCommit(without));
			int count = 0;
			while (walk.Next() != null)
				count++;
			return count;
		}
	}

	IEnumerable<Ref> References(string prefix = "refs/") => repository.GetRefDatabase().GetRefsByPrefix(prefix).Where(reference => reference.GetObjectId() != null).OrderBy(reference => reference.GetName(), StringComparer.Ordinal);

	static string TypeOf(AnyObjectId from) => from is RevObject found ? Constants.TypeString(found.GetType()) : "";
	static string MessageOf(RevObject from) => from switch { RevTag tag => tag.GetFullMessage(), RevCommit commit => commit.GetFullMessage(), _ => "" };

	void PrintTrack(string branch, bool hasBrackets)
	{
		if (FindUpstream(branch) is not var (_, id))
			return;
		string text = "";
		if (id == null)
			text = "gone";
		else {
			var (ahead, behind) = CountCommits(FindRef(branch)!.GetObjectId(), id);
			text = string.Join(", ", new[] { ahead > 0 ? $"ahead {ahead}" : null, behind > 0 ? $"behind {behind}" : null }.Where(part => part != null));
		}
		Say(text != "" && hasBrackets ? $"[{text}]" : text);
	}

	void PrintAtom(string atom, Ref reference, RevObject found)
	{
		string name = reference.GetName();
		if (atom.StartsWith('*')) {
			if (found is not RevTag)
				return;
			RevObject target = Peel(found);
			Say(atom switch { "*objectname" => target.Name(), "*objecttype" => TypeOf(target), _ => throw Fail(128, $"fatal: unknown field name: {atom}") });
			return;
		}
		string rest = atom.Contains(':') ? atom[(atom.IndexOf(':') + 1)..] : "";
		if (atom == "refname")
			Say(name);
		else if (atom == "refname:short")
			Say(Shorten(name));
		else if (atom.StartsWith("refname:lstrip=") || atom.StartsWith("refname:strip=")) {
			_ = int.TryParse(rest[(rest.IndexOf('=') + 1)..], out int count);
			Say(string.Join('/', name.Split('/').Skip(count)));
		} else if (atom is "objectname" or "objectname:short")
			Say(rest == "" ? found.Name() : Short(found));
		else if (atom == "objecttype")
			Say(TypeOf(found));
		else if (atom == "HEAD")
			Say(HeadName == name ? "*" : " ");
		else if (atom == "symref")
			Say(reference.IsSymbolic() ? reference.GetTarget().GetName() : "");
		else if (atom is "upstream" or "upstream:short")
			Say(FindUpstream(name) is var (upstream, _) ? rest == "" ? upstream : Shorten(upstream) : "");
		else if (atom is "upstream:track" or "upstream:track,nobracket")
			PrintTrack(name, !rest.Contains(','));
		else if (atom is "contents" or "subject" or "contents:subject")
			Say(atom == "contents" ? MessageOf(found) : MessageOf(found).Split('\n')[0]);
		else
			throw Fail(128, $"fatal: unknown field name: {atom}");
	}

	void PrintName(string format, Ref reference, RevObject found)
	{
		for (int i = 0; i < format.Length; i++) {
			if (format[i] != '%' || i + 1 == format.Length)
				Say(format[i].ToString());
			else if (format[i + 1] == '%')
				Say(format[i++].ToString());
			else if (format[i + 1] == '(') {
				int close = format.IndexOf(')', i);
				if (close < 0)
					throw Fail(128, $"fatal: malformed format string {format[i..]}");
				PrintAtom(format[(i + 2)..close], reference, found);
				i = close;
			} else if (ToByte(format, i + 1) is { } value) {
				Put([value]);
				i += 2;
			} else
				Say("%");
		}
		Say("\n");
	}

	/// <summary>Of two hexadecimal digits.</summary>
	static byte? ToByte(string text, int at) => at + 2 <= text.Length && byte.TryParse(text.AsSpan(at, 2), NumberStyles.AllowHexSpecifier, null, out byte value) ? value : null;

	int ForEachRef(Arguments arguments)
	{
		string format = arguments.Value("--format") ?? "%(objectname) %(objecttype)\t%(refname)";
		string? pointsAt = arguments.Value("--points-at"), merged = arguments.Value("--merged");
		arguments.End();
		if (arguments.From(0).FirstOrDefault(pattern => pattern.AsSpan().ContainsAny("*?[")) is { } unknown)
			throw Fail(129, $"error: this git knows no patterns here: {unknown}");
		ObjectId? at = pointsAt == null ? null : Find(pointsAt);
		HashSet<string>? known = null;
		if (merged != null) { // All commits of it at once: there can be many tags.
			known = [];
			using var walk = new RevWalk(repository);
			walk.SetRetainBody(false);
			walk.MarkStart(walk.ParseCommit(FindCommit(merged)));
			while (walk.Next() is { } commit)
				known.Add(commit.Name());
		}
		foreach (Ref reference in References()) {
			if (arguments.Count > 0 && !arguments.From(0).Any(pattern => PathList.IsAt(reference.GetName(), pattern)))
				continue;
			RevObject found;
			try {
				found = Parse(reference.GetObjectId());
			} catch (IOException) {
				SayError($"warning: ignoring broken ref {reference.GetName()}\n");
				continue;
			}
			RevObject target = Peel(found);
			if (known != null && !known.Contains(target.Name()) || at != null && !at.Equals((object)found) && !at.Equals((object)target))
				continue;
			PrintName(format, reference, found);
		}
		return 0;
	}

	// ---- Names for single commits. How they get to other repositories is in Command.Network.cs.

	/// <summary>All -m, or the file of -F, or null.</summary>
	string? TakeMessage(Arguments arguments)
	{
		string? file = arguments.Value("-F", "--file"), message = null;
		while (arguments.Value("-m", "--message") is { } part)
			message = message == null ? part : $"{message}\n\n{part}";
		if (file != null && message != null)
			throw Fail(128, "fatal: options '-m' and '-F' cannot be used together");
		return file == null ? message : ReadText(file);
	}

	/// <summary>The message as git keeps it: with one empty line where there are more, and without those at both ends.</summary>
	static string Clean(string message, bool hasComments) => CommitConfig.CleanText(message, hasComments ? CommitConfig.CleanupMode.STRIP : CommitConfig.CleanupMode.WHITESPACE, '#') is { Length: > 0 } text ? text.TrimEnd('\n') + "\n" : "";

	PersonIdent FindUser()
	{
		var user = repository.GetConfig().Get<UserConfig>(UserConfig.KEY);
		return user.IsCommitterNameImplicit() || user.IsCommitterEmailImplicit()
			? throw Fail(128, "Git does not know who you are. Tell it once:\n\n  git config --global user.name \"Your Name\"\n  git config --global user.email \"you@example.com\"\n") : new(repository);
	}

	/// <summary>Changes a reference, or fails.</summary>
	void SetReference(string name, AnyObjectId id, string message, bool detaches = false, bool force = true)
	{
		RefUpdate update = repository.UpdateRef(name, detaches);
		update.SetNewObjectId(id);
		update.SetForceUpdate(force);
		update.SetRefLogMessage(message, false);
		if (opened != null && name == "refs/stash")
			update.SetForceRefLog(true);
		Check(force ? update.ForceUpdate() : update.Update(), name);
	}

	static void Check(RefUpdate.Result result, string name)
	{
		if (result != RefUpdate.Result.NEW && result != RefUpdate.Result.FAST_FORWARD && result != RefUpdate.Result.FORCED && result != RefUpdate.Result.NO_CHANGE && result != RefUpdate.Result.RENAMED)
			throw Fail(128, $"fatal: cannot change '{name}': {result.ToString()!.ToLowerInvariant().Replace('_', ' ')}");
	}

	void DeleteReference(string name)
	{
		RefUpdate update = repository.UpdateRef(name);
		update.SetForceUpdate(true);
		Check(update.Delete(), name);
	}

	int Tag(Arguments arguments)
	{
		if (arguments.Flag("-s", "--sign", "-u", "--local-user", "-v", "--verify"))
			throw Fail(129, "error: this git cannot sign tags or check signatures");
		bool isAnnotated = arguments.Flag("-a", "--annotate"), force = arguments.Flag("-f", "--force"), deletes = arguments.Flag("-d", "--delete"), lists = arguments.Flag("-l", "--list");
		string? message = TakeMessage(arguments);
		arguments.End();
		if (deletes)
			return DeleteTags(arguments);
		if (lists || arguments.Count == 0 && message == null && !isAnnotated) {
			foreach (string found in References("refs/tags/").Select(reference => reference.GetName()[10..])) {
				if (arguments.Count == 0 || arguments.From(0).Any(pattern => PathList.Fits(found, pattern)))
					Say(found + "\n");
			}
			return 0;
		}
		if (arguments.Count is < 1 or > 2)
			throw Fail(129, "usage: git tag [-a] [-f] [-m <message>] <name> [<commit>]\n   or: git tag -d <name>...\n   or: git tag [-l [<pattern>...]]");
		string name = arguments[0], full = "refs/tags/" + name, start = arguments.Count > 1 ? arguments[1] : "HEAD";
		if (name.StartsWith('-') || !NGit.Repository.IsValidRefName(full))
			throw Fail(128, $"fatal: '{name}' is not a valid tag name.");
		ObjectId target = TryFind(start) ?? throw Fail(128, $"fatal: Failed to resolve '{start}' as a valid ref.");
		ObjectId? before = FindRef(full)?.GetObjectId();
		if (before != null && !force)
			throw Fail(128, $"fatal: tag '{name}' already exists");
		if (message != null || isAnnotated) {
			var tag = new TagBuilder();
			tag.SetTag(name);
			tag.SetObjectId(Parse(target));
			tag.SetTagger(FindUser());
			tag.SetMessage(Clean(message ?? throw Fail(128, "error: there is no editor for the message: use git tag -a -m \"...\""), hasComments: true));
			using ObjectInserter inserter = repository.NewObjectInserter();
			target = inserter.Insert(tag);
			inserter.Flush();
		}
		SetReference(full, target, "");
		if (before != null && !before.Equals((object)target))
			Say($"Updated tag '{name}' (was {Short(before)})\n");
		return 0;
	}

	int DeleteTags(Arguments arguments)
	{
		int code = 0;
		foreach (string name in arguments.From(0)) {
			if (FindRef("refs/tags/" + name) is not { } tag) {
				SayError($"error: tag '{name}' not found.\n");
				code = 1;
				continue;
			}
			DeleteReference(tag.GetName());
			Say($"Deleted tag '{name}' (was {Short(tag.GetObjectId())})\n");
		}
		return code;
	}
}
