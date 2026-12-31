/*
 * Copyright (C) 2013, CloudBees, Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AbbrevConfig = NGit.AbbrevConfig;
using Constants = NGit.Constants;
using FileNameMatcher = NGit.Fnmatch.FileNameMatcher;
using IRef = NGit.IRef;
using ITypedConfigGetter = NGit.ITypedConfigGetter;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevFlagSet = NGit.Revwalk.RevFlagSet;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Given a commit, show the most recent tag that is reachable from a commit.</summary>
public class DescribeCommand : GitCommand<string> {
	private readonly RevWalk w;

	/// <summary>Commit to describe.</summary>
	private RevCommit target;

	/// <summary>
	/// How many tags we'll consider as candidates.
	/// This can only go up to the number of flags JGit can support in a walk,
	/// which is 24.
	/// </summary>
	private int maxCandidates = 10;

	/// <summary>Whether to always use long output format or not.</summary>
	private bool longDesc;

	/// <summary>Pattern matchers to be applied to tags under consideration.</summary>
	private List<FileNameMatcher> matchers = new ArrayList<FileNameMatcher>();

	/// <summary>Pattern matchers to be applied to tags for exclusion.</summary>
	private List<FileNameMatcher> excludeMatchers = new ArrayList<FileNameMatcher>();

	/// <summary>Whether to use all refs in the refs/ namespace</summary>
	private bool useAll;

	/// <summary>Whether to use all tags (incl. lightweight) or not.</summary>
	private bool useTags;

	/// <summary>Whether to show a uniquely abbreviated commit hash as a fallback or not.</summary>
	private bool always;

	/// <summary>The prefix length to use when abbreviating a commit hash.</summary>
	private int abbrev = ITypedConfigGetter.UnsetInt;

	/// <summary>Constructor for DescribeCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal DescribeCommand(global::NGit.Repository repo) : base(repo) {
		Init_();
		w = new RevWalk(repo);
		w.RetainBody = false;
	}

	/// <summary>Sets the commit to be described.</summary>
	/// <param name="target">A non-null object ID to be described.</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="MissingObjectException">the supplied commit does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">the supplied id is not a commit or an annotated tag.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public virtual DescribeCommand SetTarget(ObjectId target) {
		this.target = w.ParseCommit(target);
		return this;
	}

	/// <summary>Sets the commit to be described.</summary>
	/// <param name="rev">
	/// Commit ID, tag, branch, ref, etc. See
	///            <see cref="global::NGit.Repository.Resolve"/> for
	///            allowed syntax.
	/// </param>
	/// <returns><c>this</c></returns>
	/// <exception cref="IncorrectObjectTypeException">the supplied id is not a commit or an annotated tag.</exception>
	/// <exception cref="RefNotFoundException">the given rev didn't resolve to any object.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public virtual DescribeCommand SetTarget(string rev) {
		ObjectId id = repo.Resolve(rev);
		if (id == null) {
			throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, rev));
		}
		return SetTarget(id);
	}

	/// <summary>
	/// Determine whether always to use the long format or not. When set to
	/// <c>true</c> the long format is used even the commit matches a tag.
	/// </summary>
	/// <param name="longDesc"><c>true</c> if always the long format should be used.</param>
	/// <returns><c>this</c></returns>
	/// <seealso href="https://www.kernel.org/pub/software/scm/git/docs/git-describe.html"/>
	public virtual DescribeCommand SetLong(bool longDesc) {
		this.longDesc = longDesc;
		return this;
	}

	/// <summary>
	/// Instead of using only the annotated tags, use any ref found in refs/
	/// namespace. This option enables matching any known branch,
	/// remote-tracking branch, or lightweight tag.
	/// </summary>
	/// <param name="all">
	/// <c>true</c> enables matching any ref found in refs/
	///            like setting option --all in c git
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DescribeCommand SetAll(bool all) {
		this.useAll = all;
		return this;
	}

	/// <summary>
	/// Instead of using only the annotated tags, use any tag found in refs/tags
	/// namespace. This option enables matching lightweight (non-annotated) tags
	/// or not.
	/// </summary>
	/// <param name="tags">
	/// <c>true</c> enables matching lightweight (non-annotated)
	///            tags like setting option --tags in c git
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DescribeCommand SetTags(bool tags) {
		this.useTags = tags;
		return this;
	}

	/// <summary>
	/// Always describe the commit by eventually falling back to a uniquely
	/// abbreviated commit hash if no other name matches.
	/// </summary>
	/// <param name="always">
	/// <c>true</c> enables falling back to a uniquely
	///            abbreviated commit hash
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DescribeCommand SetAlways(bool always) {
		this.always = always;
		return this;
	}

	/// <summary>Sets the prefix length to use when abbreviating an object SHA-1.</summary>
	/// <param name="abbrev">
	/// minimum length of the abbreviated string. Must be in the range
	///            [<c>AbbrevConfig#MIN_ABBREV</c>,
	///            <c>Constants#OBJECT_ID_STRING_LENGTH</c>].
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual DescribeCommand SetAbbrev(int abbrev) {
		if (abbrev == 0) {
			this.abbrev = 0;
		}
		else {
			this.abbrev = AbbrevConfig.CapAbbrev(abbrev);
		}
		return this;
	}

	private string LongDescription(IRef tag, int depth, ObjectId tip) {
		if (abbrev == 0) {
			return FormatRefName(tag.Name);
		}
		return Strings.Format("%s-%d-g%s", FormatRefName(tag.Name), Integer.ValueOf(depth), w.ObjectReader.Abbreviate(tip, abbrev).Name());
	}

	/// <summary>
	/// Sets one or more <c>glob(7)</c> patterns that tags must match to be
	/// considered. If multiple patterns are provided, tags only need match one
	/// of them.
	/// </summary>
	/// <param name="patterns">the <c>glob(7)</c> pattern or patterns</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="InvalidPatternException">if the pattern passed in was invalid.</exception>
	/// <seealso href="https://www.kernel.org/pub/software/scm/git/docs/git-describe.html"/>
	public virtual DescribeCommand SetMatch(params string[] patterns) {
		foreach (string p in patterns) {
			matchers.Add(new FileNameMatcher(p, null));
		}
		return this;
	}

	/// <summary>
	/// Sets one or more <c>glob(7)</c> patterns that tags must not match to be
	/// considered. If multiple patterns are provided, they will all be applied.
	/// </summary>
	/// <param name="patterns">the <c>glob(7)</c> pattern or patterns</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="InvalidPatternException">if the pattern passed in was invalid.</exception>
	/// <seealso href="https://www.kernel.org/pub/software/scm/git/docs/git-describe.html"/>
	public virtual DescribeCommand SetExclude(params string[] patterns) {
		foreach (string p in patterns) {
			excludeMatchers.Add(new FileNameMatcher(p, null));
		}
		return this;
	}

	internal sealed class Comparator_1 : Comparator<IRef> {
		internal Comparator_1(DescribeCommand outer_) {
			this.outer_ = outer_;
		}

		public int Compare(IRef o1, IRef o2) {
			try {
				return TagDate(o2).CompareTo(TagDate(o1));
			}
			catch (System.IO.IOException e) {
				return 0;
			}
		}

		internal Instant TagDate(IRef tag) {
			RevTag t = outer_.w.ParseTag(tag.ObjectId);
			outer_.w.ParseBody(t);
			return t.TaggerIdent.WhenAsInstant;
		}

		internal readonly DescribeCommand outer_;
	}

	private Comparator<IRef> TAG_TIE_BREAKER;

	private Optional<IRef> GetBestMatch(List<IRef> tags) {
		if (tags == null || tags.IsEmpty()) {
			return Optional.Empty<IRef>();
		}
		else if (matchers.IsEmpty() && excludeMatchers.IsEmpty()) {
			Collections.Sort<IRef>(tags, TAG_TIE_BREAKER);
			return Optional.Of<IRef>(tags.Get(0));
		}
		Stream<IRef> matchingTags;
		if (!matchers.IsEmpty()) {
			// Find the first tag that matches in the stream of all tags
			// filtered by matchers ordered by tie break order
			matchingTags = Stream.Empty<IRef>();
			foreach (FileNameMatcher matcher in matchers) {
				Stream<IRef> m = tags.Stream().Filter(new PredicateLambda<IRef>((tag) => {
					matcher.Append(FormatRefName(tag.Name));
					bool result = matcher.IsMatch();
					matcher.Reset();
					return result;
				}));
				matchingTags = Stream.Of<Stream<IRef>>(matchingTags, m).FlatMap<IRef>(new FunctionLambda<Stream<IRef>, Stream<IRef>>((i) => i));
			}
		}
		else {
			// If there are no matchers, there are only excluders
			// Assume all tags match for now before applying excluders
			matchingTags = tags.Stream();
		}
		foreach (FileNameMatcher matcher in excludeMatchers) {
			matchingTags = matchingTags.Filter(new PredicateLambda<IRef>((tag) => {
				matcher.Append(FormatRefName(tag.Name));
				bool result = matcher.IsMatch();
				matcher.Reset();
				return !result;
			}));
		}
		return matchingTags.Sorted(TAG_TIE_BREAKER).FindFirst();
	}

	private ObjectId GetObjectIdFromRef(IRef r) {
		try {
			ObjectId key = repo.RefDatabase.Peel(r).PeeledObjectId;
			if (key == null) {
				key = r.ObjectId;
			}
			return key;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	internal class Candidate_2 {
		internal readonly IRef tag;

		internal readonly RevFlag flag;

		/// <summary>
		/// This field counts number of commits that are reachable from
		/// the tip but not reachable from the tag.
		/// </summary>
		internal int depth;

		internal Candidate_2(DescribeCommand outer_, RevFlagSet val_allFlags, RevCommit commit, IRef tag) {
			this.outer_ = outer_;
			this.val_allFlags = val_allFlags;
			this.tag = tag;
			this.flag = outer_.w.NewFlag(tag.Name);
			// we'll mark all the nodes reachable from this tag accordingly
			val_allFlags.Add(flag);
			outer_.w.Carry(flag);
			commit.Add(flag);
			// As of this writing, JGit carries a flag from a child to its parents
			// right before RevWalk.next() returns, so all the flags that are added
			// must be manually carried to its parents. If that gets fixed,
			// this will be unnecessary.
			commit.Carry(flag);
		}

		/// <summary>Does this tag contain the given commit?</summary>
		internal virtual bool Reaches(RevCommit c) {
			return c.Has(flag);
		}

		internal virtual string Describe(ObjectId tip) {
			return outer_.LongDescription(tag, depth, tip);
		}

		internal readonly RevFlagSet val_allFlags;

		internal readonly DescribeCommand outer_;
	}

	/// <summary>
	/// Describes the specified commit. Target defaults to HEAD if no commit was
	/// set explicitly.
	/// </summary>
	public override string Call() {
		try {
			CheckCallable();
			if (target == null) {
				SetTarget(Constants.Head);
			}
			if (abbrev == ITypedConfigGetter.UnsetInt) {
				abbrev = AbbrevConfig.ParseFromConfig(repo).Get();
			}
			Collection<IRef> tagList = repo.RefDatabase.GetRefsByPrefix(useAll ? Constants.RRefs : Constants.RTags);
			Map<ObjectId, List<IRef>> tags = tagList.Stream().Filter(new PredicateLambda<IRef>((a0_) => this.FilterLightweightTags(a0_))).Collect<Map<ObjectId, List<IRef>>, object>(Collectors.GroupingBy<IRef, ObjectId>(new FunctionLambda<IRef, ObjectId>((a0_) => this.GetObjectIdFromRef(a0_))));
			// combined flags of all the candidate instances
			RevFlagSet allFlags = new RevFlagSet();
			List<Candidate_2> candidates = new ArrayList<Candidate_2>();
			// all the candidates we find
			// is the target already pointing to a suitable tag? if so, we are done!
			Optional<IRef> bestMatch = GetBestMatch(tags.Get(target));
			if (bestMatch.IsPresent()) {
				return longDesc ? LongDescription(bestMatch.Get(), 0, target) : FormatRefName(bestMatch.Get().Name);
			}
			w.MarkStart(target);
			int seen = 0;
			// commit seen thus far
			RevCommit c;
			while ((c = w.Next()) != null) {
				if (!c.HasAny(allFlags)) {
					// if a tag already dominates this commit,
					// then there's no point in picking a tag on this commit
					// since the one that dominates it is always more preferable
					bestMatch = GetBestMatch(tags.Get(c));
					if (bestMatch.IsPresent()) {
						Candidate_2 cd = new Candidate_2(this, allFlags, c, bestMatch.Get());
						candidates.Add(cd);
						cd.depth = seen;
					}
				}
				// if the newly discovered commit isn't reachable from a tag that we've seen
				// it counts toward the total depth.
				foreach (Candidate_2 cd in candidates) {
					if (!cd.Reaches(c)) {
						cd.depth++;
					}
				}
				// if we have search going for enough tags, we will start
				// closing down. JGit can only give us a finite number of bits,
				// so we can't track all tags even if we wanted to.
				if (candidates.Size() >= maxCandidates) {
					break;
				}
				// TODO: if all the commits in the queue of RevWalk has allFlags
				// there's no point in continuing search as we'll not discover any more
				// tags. But RevWalk doesn't expose this.
				seen++;
			}
			// at this point we aren't adding any more tags to our search,
			// but we still need to count all the depths correctly.
			while ((c = w.Next()) != null) {
				if (c.HasAll(allFlags)) {
					// no point in visiting further from here, so cut the search here
					foreach (RevCommit p in c.Parents) {
						p.Add(RevFlag.Seen);
					}
				}
				else {
					foreach (Candidate_2 cd in candidates) {
						if (!cd.Reaches(c)) {
							cd.depth++;
						}
					}
				}
			}
			// if all the nodes are dominated by all the tags, the walk stops
			if (candidates.IsEmpty()) {
				return always ? w.ObjectReader.Abbreviate(target, AbbrevConfig.CapAbbrev(abbrev)).Name() : null;
			}
			Candidate_2 best = Collections.Min<Candidate_2>(candidates, new ComparatorLambda<Candidate_2>((o1, o2) => o1.depth - o2.depth));
			return best.Describe(target);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		finally {
			SetCallable(false);
			w.Close();
		}
	}

	/// <summary>Removes the refs/ or refs/tags prefix from tag names</summary>
	/// <param name="name">the name of the tag</param>
	/// <returns>the tag name with its prefix removed</returns>
	private string FormatRefName(string name) {
		return name.StartsWithOrdinal(Constants.RTags) ? name.Substring(Constants.RTags.Length) : name.Substring(Constants.RRefs.Length);
	}

	/// <summary>Whether we use lightweight tags or not for describe Candidates</summary>
	/// <param name="ref">reference under inspection</param>
	/// <returns>
	/// true if it should be used for describe or not regarding
	///         <c>org.eclipse.jgit.api.DescribeCommand.useTags</c>
	/// </returns>
	private bool FilterLightweightTags(IRef @ref) {
		ObjectId id = @ref.ObjectId;
		try {
			return this.useAll || this.useTags || (id != null && (w.ParseTag(id) != null));
		}
		catch (System.IO.IOException e) {
			return false;
		}
	}

	private void Init_() {
		TAG_TIE_BREAKER = new Comparator_1(this);
	}
}
