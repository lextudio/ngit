/*
 * Copyright (C) 2014, Andrey Loskutov <loskutov@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Ignore.Internal;

using Sharpen;
using IIMatcher = NGit.Ignore.IIMatcher;

/// <summary>Base class for default methods as <c>toString()</c> and such.</summary>
/// <remarks>This class is immutable and thread safe.</remarks>
public abstract class AbstractMatcher : IIMatcher {
	internal readonly bool dirOnly;

	internal readonly string pattern;

	/// <param name="pattern">string to parse</param>
	/// <param name="dirOnly">true if this matcher should match only directories</param>
	internal AbstractMatcher(string pattern, bool dirOnly) {
		this.pattern = pattern;
		this.dirOnly = dirOnly;
	}

	public override string ToString() {
		return pattern;
	}

	public override int GetHashCode() {
		return pattern.GetHashCode();
	}

	public override bool Equals(object obj) {
		if ((object)this == (object)obj) {
			return true;
		}
		if (!(obj is AbstractMatcher)) {
			return false;
		}
		AbstractMatcher other = (AbstractMatcher)obj;
		return dirOnly == other.dirOnly && pattern.Equals(other.pattern);
	}

	public abstract bool Matches(string a0, bool a1, bool a2);

	public abstract bool Matches(string a0, int a1, int a2);
}
