/*
 * Copyright (C) 2011, Tomasz Zarna <Tomasz.Zarna@pl.ibm.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk.Filter;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using StopWalkException = NGit.Errors.StopWalkException;

/// <summary>Limits the number of commits output.</summary>
public class MaxCountRevFilter : RevFilter {
	private int maxCount;

	private int count;

	/// <summary>Create a new max count filter.</summary>
	/// <param name="maxCount">the limit</param>
	/// <returns>a new filter</returns>
	public static RevFilter Create(int maxCount) {
		if (maxCount < 0) {
			throw new System.ArgumentException(JGitText.Get().maxCountMustBeNonNegative);
		}
		return new MaxCountRevFilter(maxCount);
	}

	private MaxCountRevFilter(int maxCount) {
		this.count = 0;
		this.maxCount = maxCount;
	}

	public override bool Include(RevWalk walker, RevCommit cmit) {
		count++;
		if (count > maxCount) {
			throw StopWalkException.Instance;
		}
		return true;
	}

	public override RevFilter Clone() {
		return new MaxCountRevFilter(maxCount);
	}
}
