/*
 * Copyright (C) 2013, Robin Stocker <robin@nibor.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk.Filter;

using Sharpen;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using StopWalkException = NGit.Errors.StopWalkException;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>
/// For testing an array of <see cref="TreeFilter"/>
/// during a <see cref="TreeWalk"/> for each entry and
/// returning the result as a bitmask.
/// </summary>
public class TreeFilterMarker {
	private readonly TreeFilter[] filters;

	/// <summary>
	/// Construct a TreeFilterMarker. Note that it is stateful and can only be
	/// used for one walk loop.
	/// </summary>
	/// <param name="markTreeFilters">
	/// the filters to use for marking, must not have more elements
	///            than <c>java.lang.Integer.SIZE</c>.
	/// </param>
	/// <exception cref="System.ArgumentException">if more tree filters are passed than possible</exception>
	public TreeFilterMarker(TreeFilter[] markTreeFilters) {
		if (markTreeFilters.Length > Integer.SIZE) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().treeFilterMarkerTooManyFilters, Integer.ValueOf(Integer.SIZE), Integer.ValueOf(markTreeFilters.Length)));
		}
		filters = new TreeFilter[markTreeFilters.Length];
		JavaSystem.Arraycopy(markTreeFilters, 0, filters, 0, markTreeFilters.Length);
	}

	/// <summary>
	/// Test the filters against the walk. Returns a bitmask where each bit
	/// represents the result of a call to
	/// <see cref="TreeFilter.Include"/>,
	/// ordered by the index for which the tree filters were passed in the
	/// constructor.
	/// </summary>
	/// <param name="walk">the walk from which to test the current entry</param>
	/// <returns>the marks bitmask</returns>
	/// <exception cref="MissingObjectException">
	/// as thrown by
	///             <see cref="TreeFilter.Include"/>
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// as thrown by
	///             <see cref="TreeFilter.Include"/>
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// as thrown by
	///             <see cref="TreeFilter.Include"/>
	/// </exception>
	public virtual int GetMarks(TreeWalk walk) {
		int marks = 0;
		for (int index = 0; index < filters.Length; index++) {
			TreeFilter filter = filters[index];
			if (filter != null) {
				try {
					bool marked = filter.Include(walk);
					if (marked) {
						marks |= (1 << index);
					}
				}
				catch (StopWalkException e) {
					// Don't check tree filter anymore, it will no longer
					// match
					filters[index] = null;
				}
			}
		}
		return marks;
	}
}
