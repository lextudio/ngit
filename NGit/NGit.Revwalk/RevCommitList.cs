/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using RevFilter = NGit.Revwalk.Filter.RevFilter;

/// <summary>An ordered list of <see cref="RevCommit"/> subclasses.</summary>
/// <typeparam name="E">type of subclass of RevCommit the list is storing.</typeparam>
public class RevCommitList<E> : RevObjectList<E> where E : RevCommit {
	internal RevWalk walker;

	public override void Clear() {
		base.Clear();
		walker = null;
	}

	/// <summary>Apply a flag to all commits matching the specified filter.</summary>
	/// <param name="matching">
	/// the filter to test commits with. If the filter includes a
	///            commit it will have the flag set; if the filter does not
	///            include the commit the flag will be unset.
	/// </param>
	/// <param name="flag">
	/// the flag to apply (or remove). Applications are responsible
	///            for allocating this flag from the source RevWalk.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// revision filter needed to read additional objects, but an
	///             error occurred while reading the pack files or loose objects
	///             of the repository.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// revision filter needed to read additional objects, but an
	///             object was not of the correct type. Repository corruption may
	///             have occurred.
	/// </exception>
	/// <exception cref="MissingObjectException">
	/// revision filter needed to read additional objects, but an
	///             object that should be present was not found. Repository
	///             corruption may have occurred.
	/// </exception>
	/// <remarks>
	/// Same as <c>applyFlag(matching, flag, 0, size())</c>, but without
	/// the incremental behavior.
	/// </remarks>
	public virtual void ApplyFlag(RevFilter matching, RevFlag flag) {
		ApplyFlag(matching, flag, 0, Size());
	}

	/// <summary>Apply a flag to all commits matching the specified filter.</summary>
	/// <param name="matching">
	/// the filter to test commits with. If the filter includes a
	///            commit it will have the flag set; if the filter does not
	///            include the commit the flag will be unset.
	/// </param>
	/// <param name="flag">
	/// the flag to apply (or remove). Applications are responsible
	///            for allocating this flag from the source RevWalk.
	/// </param>
	/// <param name="rangeBegin">
	/// first commit within the list to begin testing at, inclusive.
	///            Must not be negative, but may be beyond the end of the list.
	/// </param>
	/// <param name="rangeEnd">
	/// last commit within the list to end testing at, exclusive. If
	///            smaller than or equal to <c>rangeBegin</c> then no
	///            commits will be tested.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// revision filter needed to read additional objects, but an
	///             error occurred while reading the pack files or loose objects
	///             of the repository.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// revision filter needed to read additional objects, but an
	///             object was not of the correct type. Repository corruption may
	///             have occurred.
	/// </exception>
	/// <exception cref="MissingObjectException">
	/// revision filter needed to read additional objects, but an
	///             object that should be present was not found. Repository
	///             corruption may have occurred.
	/// </exception>
	/// <remarks>
	/// This version allows incremental testing and application, such as from a
	/// background thread that needs to periodically halt processing and send
	/// updates to the UI.
	/// </remarks>
	public virtual void ApplyFlag(RevFilter matching, RevFlag flag, int rangeBegin, int rangeEnd) {
		RevWalk w = flag.GetRevWalk();
		rangeEnd = JavaMath.Min(rangeEnd, Size());
		while (rangeBegin < rangeEnd) {
			int index = rangeBegin;
			RevObjectList.Block s = contents;
			while (s.shift > 0) {
				int i = index >> s.shift;
				index -= i << s.shift;
				s = (RevObjectList.Block)s.contents[i];
			}
			while (rangeBegin++ < rangeEnd && index < RevObjectList.BLOCK_SIZE) {
				RevCommit c = (RevCommit)s.contents[index++];
				if (matching.Include(w, c)) {
					c.Add(flag);
				}
				else {
					c.Remove(flag);
				}
			}
		}
	}

	/// <summary>Remove the given flag from all commits.</summary>
	/// <param name="flag">
	/// the flag to remove. Applications are responsible for
	///            allocating this flag from the source RevWalk.
	/// </param>
	/// <remarks>
	/// Same as <c>clearFlag(flag, 0, size())</c>, but without the
	/// incremental behavior.
	/// </remarks>
	public virtual void ClearFlag(RevFlag flag) {
		ClearFlag(flag, 0, Size());
	}

	/// <summary>Remove the given flag from all commits.</summary>
	/// <param name="flag">
	/// the flag to remove. Applications are responsible for
	///            allocating this flag from the source RevWalk.
	/// </param>
	/// <param name="rangeBegin">
	/// first commit within the list to begin testing at, inclusive.
	///            Must not be negative, but may be beyond the end of the list.
	/// </param>
	/// <param name="rangeEnd">
	/// last commit within the list to end testing at, exclusive. If
	///            smaller than or equal to <c>rangeBegin</c> then no
	///            commits will be tested.
	/// </param>
	/// <remarks>
	/// This method is actually implemented in terms of:
	/// <c>applyFlag(RevFilter.NONE, flag, rangeBegin, rangeEnd)</c>.
	/// </remarks>
	public virtual void ClearFlag(RevFlag flag, int rangeBegin, int rangeEnd) {
		try {
			ApplyFlag(RevFilter.NONE, flag, rangeBegin, rangeEnd);
		}
		catch (System.IO.IOException e) {
			// Never happen. The filter we use does not throw any
			// exceptions, for any reason.
		}
	}

	/// <summary>Find the next commit that has the given flag set.</summary>
	/// <param name="flag">the flag to test commits against.</param>
	/// <param name="begin">
	/// first commit index to test at. Applications may wish to begin
	///            at 0, to test the first commit in the list.
	/// </param>
	/// <returns>
	/// index of the first commit at or after index <c>begin</c>
	///         that has the specified flag set on it; -1 if no match is found.
	/// </returns>
	public virtual int IndexOf(RevFlag flag, int begin) {
		while (begin < Size()) {
			int index = begin;
			RevObjectList.Block s = contents;
			while (s.shift > 0) {
				int i = index >> s.shift;
				index -= i << s.shift;
				s = (RevObjectList.Block)s.contents[i];
			}
			while (begin++ < Size() && index < RevObjectList.BLOCK_SIZE) {
				RevCommit c = (RevCommit)s.contents[index++];
				if (c.Has(flag)) {
					return begin;
				}
			}
		}
		return -1;
	}

	/// <summary>Find the next commit that has the given flag set.</summary>
	/// <param name="flag">the flag to test commits against.</param>
	/// <param name="begin">
	/// first commit index to test at. Applications may wish to begin
	///            at <c>size()-1</c>, to test the last commit in the
	///            list.
	/// </param>
	/// <returns>
	/// index of the first commit at or before index <c>begin</c>
	///         that has the specified flag set on it; -1 if no match is found.
	/// </returns>
	public virtual int LastIndexOf(RevFlag flag, int begin) {
		begin = JavaMath.Min(begin, Size() - 1);
		while (begin >= 0) {
			int index = begin;
			RevObjectList.Block s = contents;
			while (s.shift > 0) {
				int i = index >> s.shift;
				index -= i << s.shift;
				s = (RevObjectList.Block)s.contents[i];
			}
			while (begin-- >= 0 && index >= 0) {
				RevCommit c = (RevCommit)s.contents[index--];
				if (c.Has(flag)) {
					return begin;
				}
			}
		}
		return -1;
	}

	/// <summary>Set the revision walker this list populates itself from.</summary>
	/// <param name="w">the walker to populate from.</param>
	/// <seealso cref="RevCommitList{E}.FillTo"/>
	public virtual void Source(RevWalk w) {
		walker = w;
	}

	/// <summary>Is this list still pending more items?</summary>
	/// <value>
	/// true if <see cref="RevCommitList{E}.FillTo"/> might be able to extend the list
	///         size when called.
	/// </value>
	public virtual bool IsPending => walker != null;

	/// <summary>Ensure this list contains at least a specified number of commits.</summary>
	/// <param name="highMark">
	/// number of commits the caller wants this list to contain when
	///            the fill operation is complete.
	/// </param>
	/// <exception cref="System.IO.IOException">see <see cref="RevWalk.Next"/></exception>
	/// <exception cref="IncorrectObjectTypeException">see <see cref="RevWalk.Next"/></exception>
	/// <exception cref="MissingObjectException">see <see cref="RevWalk.Next"/></exception>
	/// <remarks>
	/// The revision walker specified by <see cref="RevCommitList{E}.Source"/> is pumped until
	/// the given number of commits are contained in this list. If there are
	/// fewer total commits available from the walk then the method will return
	/// early. Callers can test the final size of the list by <c>size()</c> to
	/// determine if the high water mark specified was met.
	/// </remarks>
	public virtual void FillTo(int highMark) {
		if (walker == null || size > highMark) {
			return;
		}
		RevCommit c = walker.Next();
		if (c == null) {
			walker = null;
			return;
		}
		Enter(size, (E)(object)c);
		Add((E)(object)c);
		while (size <= highMark) {
			int index = size;
			RevObjectList.Block s = contents;
			while (index >> s.shift >= RevObjectList.BLOCK_SIZE) {
				s = new RevObjectList.Block(s.shift + RevObjectList.BLOCK_SHIFT);
				s.contents[0] = contents;
				contents = s;
			}
			while (s.shift > 0) {
				int i = index >> s.shift;
				index -= i << s.shift;
				if (s.contents[i] == null) {
					s.contents[i] = new RevObjectList.Block(s.shift - RevObjectList.BLOCK_SHIFT);
				}
				s = (RevObjectList.Block)s.contents[i];
			}
			object[] dst = s.contents;
			while (size <= highMark && index < RevObjectList.BLOCK_SIZE) {
				c = walker.Next();
				if (c == null) {
					walker = null;
					return;
				}
				Enter(size++, (E)(object)c);
				dst[index++] = c;
			}
		}
	}

	/// <summary>
	/// Ensures all commits until the given commit are loaded. The revision
	/// walker specified by <see cref="RevCommitList{E}.Source"/> is pumped until the
	/// specified commit is loaded. Callers can test the final size of the list
	/// by <c>size()</c> to determine if the high water mark specified was met.
	/// </summary>
	/// <param name="commitToLoad">
	/// commit the caller wants this list to contain when the fill
	///            operation is complete.
	/// </param>
	/// <param name="highMark">
	/// maximum number of commits the caller wants this list to
	///            contain when the fill operation is complete. If highMark is 0
	///            the walk is pumped until the specified commit or the end of
	///            the walk is reached.
	/// </param>
	/// <exception cref="System.IO.IOException">see <see cref="RevWalk.Next"/></exception>
	/// <exception cref="IncorrectObjectTypeException">see <see cref="RevWalk.Next"/></exception>
	/// <exception cref="MissingObjectException">see <see cref="RevWalk.Next"/></exception>
	public virtual void FillTo(RevCommit commitToLoad, int highMark) {
		if (walker == null || commitToLoad == null || (highMark > 0 && size > highMark)) {
			return;
		}
		RevCommit c = walker.Next();
		if (c == null) {
			walker = null;
			return;
		}
		Enter(size, (E)(object)c);
		Add((E)(object)c);
		while ((highMark == 0 || size <= highMark) && !c.Equals(commitToLoad)) {
			int index = size;
			RevObjectList.Block s = contents;
			while (index >> s.shift >= RevObjectList.BLOCK_SIZE) {
				s = new RevObjectList.Block(s.shift + RevObjectList.BLOCK_SHIFT);
				s.contents[0] = contents;
				contents = s;
			}
			while (s.shift > 0) {
				int i = index >> s.shift;
				index -= i << s.shift;
				if (s.contents[i] == null) {
					s.contents[i] = new RevObjectList.Block(s.shift - RevObjectList.BLOCK_SHIFT);
				}
				s = (RevObjectList.Block)s.contents[i];
			}
			object[] dst = s.contents;
			while ((highMark == 0 || size <= highMark) && index < RevObjectList.BLOCK_SIZE && !c.Equals(commitToLoad)) {
				c = walker.Next();
				if (c == null) {
					walker = null;
					return;
				}
				Enter(size++, (E)(object)c);
				dst[index++] = c;
			}
		}
	}

	/// <summary>Optional callback invoked when commits enter the list by fillTo.</summary>
	/// <param name="index">the list position this object will appear at.</param>
	/// <param name="e">the object being added (or set) into the list.</param>
	/// <remarks>This method is only called during <see cref="RevCommitList{E}.FillTo"/>.</remarks>
	protected internal virtual void Enter(int index, E e) {
		// Do nothing by default.
	}
}
