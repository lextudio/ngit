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

/// <summary>Filter that includes commits after a configured number are skipped.</summary>
public class SkipRevFilter : RevFilter {
	private readonly int skip;

	private int count;

	/// <summary>Create a new skip filter.</summary>
	/// <param name="skip">the number of commits to skip</param>
	/// <returns>a new filter</returns>
	public static RevFilter Create(int skip) {
		if (skip < 0) {
			throw new System.ArgumentException(JGitText.Get().skipMustBeNonNegative);
		}
		return new SkipRevFilter(skip);
	}

	private SkipRevFilter(int skip) {
		this.skip = skip;
	}

	public override bool Include(RevWalk walker, RevCommit cmit) {
		if (skip > count++) {
			return false;
		}
		return true;
	}

	public override RevFilter Clone() {
		return new SkipRevFilter(skip);
	}
}
