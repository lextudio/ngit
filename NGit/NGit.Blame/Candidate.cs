/*
 * Copyright (C) 2011, 2019 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Blame;

using Sharpen;
using Constants = NGit.Constants;
using Edit = NGit.Diff.Edit;
using EditList = NGit.Diff.EditList;
using JGitText = NGit.Internal.JGitText;
using LfsFactory = NGit.Util.LfsFactory;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using PersonIdent = NGit.PersonIdent;
using RawText = NGit.Diff.RawText;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>A source that may have supplied some (or all) of the result file.</summary>
/// <remarks>
/// Candidates are kept in a queue by BlameGenerator, allowing the generator to
/// perform a parallel search down the parents of any merges that are discovered
/// during the history traversal. Each candidate retains a <c>regionList</c>
/// describing sections of the result file the candidate has taken responsibility
/// for either directly or indirectly through its history. Actual blame from this
/// region list will be assigned to the candidate when its ancestor commit(s) are
/// themselves converted into Candidate objects and the ancestor's candidate uses
/// <c>takeBlame(EditList, Candidate)</c> to accept responsibility for sections
/// of the result.
/// </remarks>
internal class Candidate {
	/// <summary>Next candidate in the candidate queue.</summary>
	internal Candidate queueNext;

	/// <summary>Commit being considered (or blamed, depending on state).</summary>
	internal RevCommit sourceCommit;

	/// <summary>Path of the candidate file in <c>sourceCommit</c>.</summary>
	internal PathFilter sourcePath;

	/// <summary>Unique name of the candidate blob in <c>sourceCommit</c>.</summary>
	internal ObjectId sourceBlob;

	/// <summary>Complete contents of the file in <c>sourceCommit</c>.</summary>
	internal RawText sourceText;

	/// <summary>Chain of regions this candidate may be blamed for.</summary>
	/// <remarks>
	/// This list is always kept sorted by resultStart order, making it simple to
	/// merge-join with the sorted EditList during blame assignment.
	/// </remarks>
	internal Region regionList;

	/// <summary>Score assigned to the rename to this candidate.</summary>
	/// <remarks>
	/// Consider the history "A&lt;-B&lt;-C". If the result file S in C was
	/// renamed to R in B, the rename score for this rename will be held in this
	/// field by the candidate object for B. By storing the score with B, the
	/// application can see what the rename score was as it makes the transition
	/// from C/S to B/R. This may seem backwards since it was C that performed
	/// the rename, but the application doesn't learn about path R until B.
	/// </remarks>
	internal int renameScore;

	/// <summary>repository used for LFS blob handling</summary>
	private Repository sourceRepository;

	internal Candidate(Repository repo, RevCommit commit, PathFilter path) {
		sourceRepository = repo;
		sourceCommit = commit;
		sourcePath = path;
	}

	internal virtual void BeginResult(RevWalk rw) {
		rw.ParseBody(sourceCommit);
	}

	internal virtual int GetParentCount() {
		return sourceCommit.ParentCount;
	}

	internal virtual RevCommit GetParent(int idx) {
		return sourceCommit.GetParent(idx);
	}

	internal virtual Candidate GetNextCandidate(int idx) {
		return null;
	}

	internal virtual bool Has(RevFlag flag) {
		return sourceCommit.Has(flag);
	}

	internal virtual void Add(RevFlag flag) {
		sourceCommit.Add(flag);
	}

	internal virtual void Remove(RevFlag flag) {
		sourceCommit.Remove(flag);
	}

	internal virtual int Time => sourceCommit.CommitTime;

	internal virtual PersonIdent Author => sourceCommit.AuthorIdent;

	internal virtual Candidate Create(Repository repo, RevCommit commit, PathFilter path) {
		return new Candidate(repo, commit, path);
	}

	internal virtual Candidate Copy(RevCommit commit) {
		Candidate r = Create(sourceRepository, commit, sourcePath);
		r.sourceBlob = sourceBlob;
		r.sourceText = sourceText;
		r.regionList = regionList;
		r.renameScore = renameScore;
		return r;
	}

	internal virtual void LoadText(ObjectReader reader) {
		ObjectLoader ldr = LfsFactory.GetInstance().ApplySmudgeFilter(sourceRepository, reader.Open(sourceBlob, Constants.OBJ_BLOB), LfsFactory.GetAttributesForPath(sourceRepository, sourcePath.Path, sourceCommit).Get(Constants.ATTR_DIFF));
		sourceText = new RawText(ldr.GetCachedBytes(Integer.MAX_VALUE));
	}

	internal virtual void TakeBlame(EditList editList, Candidate child) {
		Blame(editList, this, child, false);
	}

	internal virtual void TakeBlame(EditList editList, Candidate child, bool isChildIgnored) {
		Blame(editList, this, child, isChildIgnored);
	}

	private static void Blame(EditList editList, Candidate a, Candidate b, bool ignoreB) {
		Region r = b.ClearRegionList();
		Region aTail = null;
		Region bTail = null;
		int eCnt = editList.Size();
		int eIdx = 0;
		// If there are no more regions left, neither side has any
		// more responsibility for the result. Remaining edits can
		// be safely ignored.
		while (r != null) {
			// The region list is sorted by result position, but its source
			// positions are not always disjoint and increasing. For example,
			// they go backwards when regions from different branches were
			// merged into one list, and they repeat when an ignored commit
			// mapped several lines onto the same parent line. In forward
			// blame, go back to the first edit that does not end before this
			// region. Skip ReverseCandidate because reverse blame copies
			// regions across merge branches, so rewinding can emit the same
			// deletion twice.
			if (!(b is Candidate.ReverseCandidate)) {
				while (eIdx > 0 && r.sourceStart < editList.Get(eIdx - 1).EndB) {
					eIdx--;
				}
			}
			if (eIdx == eCnt) {
				// No more edits ahead. Pass the blame onto A, shifting
				// sourceStart when the region is after the last edit (a
				// ReverseCandidate can reach here without rewinding).
				Edit last = editList.Get(eCnt - 1);
				Region next = r.next;
				if (last.EndB <= r.sourceStart) {
					r.sourceStart -= last.EndB - last.EndA;
				}
				r.next = null;
				if (aTail == null) {
					a.regionList = r;
				}
				else {
					aTail.next = r;
				}
				aTail = r;
				r = next;
				continue;
			}
			Edit e = editList.Get(eIdx);
			// Edit ends before the next candidate region. Skip the edit.
			if (e.EndB <= r.sourceStart) {
				eIdx++;
				continue;
			}
			// Next candidate region starts before the edit. Assign some
			// of the blame onto A, but possibly split and also on B.
			if (r.sourceStart < e.BeginB) {
				int d = e.BeginB - r.sourceStart;
				if (r.length <= d) {
					// Pass the blame for this region onto A.
					Region next = r.next;
					r.sourceStart = e.BeginA - d;
					aTail = Add(aTail, a, r);
					r = next;
					continue;
				}
				// Split the region and assign some to A, some to B.
				aTail = Add(aTail, a, r.SplitFirst(e.BeginA - d, d));
				r.SlideAndShrink(d);
			}
			// At this point e.getBeginB() <= r.sourceStart.
			// An empty edit on the B side isn't relevant to this split,
			// as it does not overlap any candidate region.
			if (e.LengthB == 0) {
				eIdx++;
				continue;
			}
			// If the region ends before the edit, blame on B (or pass to A if B is ignored).
			int rEnd = r.sourceStart + r.length;
			if (rEnd <= e.EndB) {
				Region next = r.next;
				if (ignoreB) {
					aTail = AddIgnoredEdit(aTail, a, r, e);
				}
				else {
					bTail = Add(bTail, b, r);
				}
				r = next;
				if (rEnd == e.EndB) {
					eIdx++;
				}
				continue;
			}
			// This region extends beyond the edit. Blame the first
			// half of the region on B (or pass to A if B is ignored), and process the rest after.
			int len = e.EndB - r.sourceStart;
			Region firstHalf = r.SplitFirst(r.sourceStart, len);
			if (ignoreB) {
				aTail = AddIgnoredEdit(aTail, a, firstHalf, e);
			}
			else {
				bTail = Add(bTail, b, firstHalf);
			}
			r.SlideAndShrink(len);
			eIdx++;
		}
	}

	/// <summary>Map a candidate region from an ignored child candidate onto its parent.</summary>
	/// <param name="aTail">current tail of region list for Candidate A.</param>
	/// <param name="a">parent candidate receiving the transferred blame regions.</param>
	/// <param name="r">source region from child candidate being evaluated.</param>
	/// <param name="e">diff edit between parent Candidate A and child Candidate B.</param>
	/// <returns>new tail of the region list for Candidate A.</returns>
	/// <remarks>
	/// <para>
	/// The edit blames some lines in Candidate B, but B is ignored, so we move
	/// the blame to Candidate A adapting the line numbers.
	/// </para><para>
	/// For 1:1 edits (such as formatting or re-indentation), candidate regions
	/// are mapped directly into parent coordinates in O(1). For insertions or
	/// expansions, lines are mapped individually and clamped within parent
	/// bounds to prevent overrunning into unrelated lines in parent Candidate A.</para>
	/// </remarks>
	private static Region AddIgnoredEdit(Region aTail, Candidate a, Region r, Edit e) {
		int maxA = (a.sourceText != null && a.sourceText.Size() > 0) ? a.sourceText.Size() - 1 : 0;
		int offset = r.sourceStart - e.BeginB;
		// Fast path: contiguous 1:1 mapping (e.g. reformatting/re-indentation)
		// where all lines in region r fit within parent edit length A.
		if (e.LengthA > 0 && offset >= 0 && offset + r.length <= e.LengthA) {
			int aStart = JavaMath.Min(JavaMath.Max(0, e.BeginA + offset), maxA);
			if (aStart + r.length - 1 <= maxA) {
				return Add(aTail, a, new Region(r.resultStart, aStart, r.length));
			}
		}
		// Hunk expansion or pure insertion: map lines individually and clamp
		// within parent boundaries so trailing lines do not overrun into
		// unrelated lines in parent A.
		int rEnd = r.sourceStart + r.length;
		int curRs = r.resultStart;
		for (int bLine = r.sourceStart; bLine < rEnd; bLine++, curRs++) {
			int aLine = TranslateBIntoA(bLine, e, maxA);
			aTail = Add(aTail, a, new Region(curRs, aLine, 1));
		}
		return aTail;
	}

	private static int TranslateBIntoA(int bLine, Edit e, int maxA) {
		int curOffset = bLine - e.BeginB;
		if (e.LengthA == 0) {
			// Pure insertion: anchor to the insertion point in parent
			return Clamp(e.BeginA, 0, maxA);
		}
		if (curOffset < e.LengthA) {
			// 1:1 line mapping (e.g. reformatting/re-indentation)
			return Clamp(e.BeginA + curOffset, 0, maxA);
		}
		// Hunk expansion: clamp trailing lines to last parent line in edit
		return Clamp(e.BeginA + e.LengthA - 1, 0, maxA);
	}

	private static int Clamp(int val, int min, int max) {
		return JavaMath.Min(JavaMath.Max(val, min), max);
	}

	private static Region Add(Region aTail, Candidate a, Region n) {
		// If there is no region on the list, use only this one.
		if (aTail == null) {
			a.regionList = n;
			n.next = null;
			return n;
		}
		// If the prior region ends exactly where the new region begins
		// in both the result and the source, combine these together into
		// one contiguous region. This occurs when intermediate commits
		// have inserted and deleted lines in the middle of a region. Try
		// to report this region as a single region to the application,
		// rather than in fragments.
		if (aTail.resultStart + aTail.length == n.resultStart && aTail.sourceStart + aTail.length == n.sourceStart) {
			aTail.length += n.length;
			return aTail;
		}
		// Append the region onto the end of the list.
		aTail.next = n;
		n.next = null;
		return n;
	}

	private Region ClearRegionList() {
		Region r = regionList;
		regionList = null;
		return r;
	}

	internal virtual bool CanMergeRegions(Candidate other) {
		return Objects.Equals(sourceCommit, other.sourceCommit) && sourcePath.Path.Equals(other.sourcePath.Path);
	}

	internal virtual void MergeRegions(Candidate other) {
		// regionList is always sorted by resultStart. Merge join two
		// linked lists, preserving the ordering. Combine neighboring
		// regions to reduce the number of results seen by callers.
		Region a = ClearRegionList();
		Region b = other.ClearRegionList();
		Region t = null;
		while (a != null && b != null) {
			if (a.resultStart < b.resultStart) {
				Region n = a.next;
				t = Add(t, this, a);
				a = n;
			}
			else {
				Region n = b.next;
				t = Add(t, this, b);
				b = n;
			}
		}
		if (a != null) {
			Region n = a.next;
			t = Add(t, this, a);
			t.next = n;
		}
		else {
			Region n = b.next;
			t = Add(t, this, b);
			t.next = n;
		}
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append("Candidate[");
		r.Append(sourcePath.Path);
		if (sourceCommit != null) {
			r.Append(" @ ").Append(sourceCommit.Abbreviate(6).Name());
		}
		if (regionList != null) {
			r.Append(" regions:").Append(regionList);
		}
		r.Append("]");
		return r.ToString();
	}

	/// <summary>Special candidate type used for reverse blame.</summary>
	/// <remarks>
	/// Reverse blame inverts the commit history graph to follow from a commit to
	/// its descendant children, rather than the normal history direction of
	/// child to parent. These types require a <see cref="ReverseWalk.ReverseCommit"/> which keeps
	/// children pointers, allowing reverse navigation of history.
	/// </remarks>
	internal sealed class ReverseCandidate : Candidate {
		internal ReverseCandidate(Repository repo, ReverseWalk.ReverseCommit commit, PathFilter path) : base(repo, commit, path) {
		}

		internal override int GetParentCount() {
			return ((ReverseWalk.ReverseCommit)sourceCommit).ChildCount;
		}

		internal override RevCommit GetParent(int idx) {
			return ((ReverseWalk.ReverseCommit)sourceCommit).GetChild(idx);
		}

		internal override int Time {
			get {
				// Invert the timestamp so newer dates sort older.
				return -sourceCommit.CommitTime;
			}
		}

		internal override Candidate Create(Repository repo, RevCommit commit, PathFilter path) {
			return new Candidate.ReverseCandidate(repo, (ReverseWalk.ReverseCommit)commit, path);
		}

		public override string ToString() {
			return "Reverse" + base.ToString();
			//$NON-NLS-1$
		}
	}

	/// <summary>A <see cref="Candidate"/> to blame a working tree file in conflict state.</summary>
	/// <remarks>
	/// Contrary to <see cref="Candidate.BlobCandidate"/>, it expects to be given the parent
	/// commits (typically HEAD and the MERGE_HEADs) and behaves like a merge
	/// commit during blame. It does not consider a previously pushed
	/// Candidate as its parent.
	/// </remarks>
	internal sealed class HeadCandidate : Candidate {
		internal List<RevCommit> parents;

		internal HeadCandidate(Repository repo, PathFilter path, List<RevCommit> parents) : base(repo, null, path) {
			this.parents = parents;
		}

		internal override void BeginResult(RevWalk rw) {
			// Blob candidates have nothing to prepare.
		}

		internal override int GetParentCount() {
			return parents.Size();
		}

		internal override RevCommit GetParent(int idx) {
			return parents.Get(idx);
		}

		internal override bool Has(RevFlag flag) {
			return true;
			// Pretend flag was added; sourceCommit is null.
		}

		internal override void Add(RevFlag flag) {
			// Do nothing, sourceCommit is null.
		}

		internal override void Remove(RevFlag flag) {
			// Do nothing, sourceCommit is null.
		}

		internal override int Time => Integer.MAX_VALUE;

		internal override PersonIdent Author {
			get {
				return new PersonIdent(JGitText.Get().blameNotCommittedYet, "");
				//$NON-NLS-1$
			}
		}
	}

	/// <summary>Candidate loaded from a file source, and not a commit.</summary>
	/// <remarks>
	/// The <c>Candidate.sourceCommit</c> field is always null on this type of
	/// candidate. Instead history traversal follows the single <c>parent</c>
	/// field to discover the next Candidate. Often this is a normal Candidate
	/// type that has a valid sourceCommit.
	/// </remarks>
	internal sealed class BlobCandidate : Candidate {
		/// <summary>Next candidate to pass blame onto.</summary>
		/// <remarks>
		/// When computing the differences that this candidate introduced to the
		/// file content, the parent's sourceText is used as the base.
		/// </remarks>
		internal Candidate parent;

		/// <summary>Author name to refer to this blob with.</summary>
		internal string description;

		internal BlobCandidate(Repository repo, string name, PathFilter path) : base(repo, null, path) {
			description = name;
		}

		internal override void BeginResult(RevWalk rw) {
			// Blob candidates have nothing to prepare.
		}

		internal override int GetParentCount() {
			return parent != null ? 1 : 0;
		}

		internal override RevCommit GetParent(int idx) {
			return null;
		}

		internal override Candidate GetNextCandidate(int idx) {
			return parent;
		}

		internal override bool Has(RevFlag flag) {
			return true;
			// Pretend flag was added; sourceCommit is null.
		}

		internal override void Add(RevFlag flag) {
			// Do nothing, sourceCommit is null.
		}

		internal override void Remove(RevFlag flag) {
			// Do nothing, sourceCommit is null.
		}

		internal override int Time => Integer.MAX_VALUE;

		internal override PersonIdent Author {
			get {
				return new PersonIdent(description, "");
				//$NON-NLS-1$
			}
		}
	}
}
