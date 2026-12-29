/*
 * Copyright (C) 2008, 2022 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using Ref = NGit.Ref;

/*
 * Describes how refs in one repository copy into another repository.
 * <p>
 * A ref specification provides matching support and limited rules to rewrite a
 * reference in one repository to another reference in another repository.
 */
public class RefSpec {
	/*
	 * Suffix for wildcard ref spec component, that indicate matching all refs
	 * with specified prefix.
	 */
	public const string WILDCARD_SUFFIX = "/*";

	//$NON-NLS-1$
	/*
	 * Check whether provided string is a wildcard ref spec component.
	 *
	 * @param s
	 *            ref spec component - string to test. Can be null.
	 * @return true if provided string is a wildcard ref spec component.
	 */
	public static bool IsWildcard(string s) {
		return s != null && s.Contains("*");
		//$NON-NLS-1$
	}

	/* Does this specification ask for forced updated (rewind/reset)? */
	private bool force;

	/* Is this specification actually a wildcard match? */
	private bool wildcard;

	/* Is this the special ":" RefSpec? */
	private bool matching;

	/* Is this a negative refspec. */
	private bool negative;

	/*
	 * How strict to be about wildcards.
	 *
	 * @since 4.5
	 */
	public class WildcardMode : Sharpen.Enum {
		/*
		 * Reject refspecs with an asterisk on the source side and not the
		 * destination side or vice versa. This is the mode used by FetchCommand
		 * and PushCommand to create a one-to-one mapping between source and
		 * destination refs.
		 */
		public static readonly WildcardMode REQUIRE_MATCH = (WildcardMode)new WildcardMode().Init("REQUIRE_MATCH", 0);

		/*
		 * Allow refspecs with an asterisk on only one side. This can create a
		 * many-to-one mapping between source and destination refs, so
		 * expandFromSource and expandFromDestination are not usable in this
		 * mode.
		 */
		public static readonly WildcardMode ALLOW_MISMATCH = (WildcardMode)new WildcardMode().Init("ALLOW_MISMATCH", 1);

		private static readonly WildcardMode[] values_ = { REQUIRE_MATCH, ALLOW_MISMATCH };

		public static WildcardMode[] Values() {
			return (WildcardMode[])values_.Clone();
		}

		public static WildcardMode ValueOf(string name) {
			return (WildcardMode)Sharpen.Enum.ValueOf(typeof(WildcardMode), name);
		}
	}

	/* Whether a wildcard is allowed on one side but not the other. */
	private RefSpec.WildcardMode allowMismatchedWildcards;

	/* Name of the ref(s) we would copy from. */
	private string srcName;

	/* Name of the ref(s) we would copy into. */
	private string dstName;

	/*
	 * Construct an empty RefSpec.
	 * <p>
	 * A newly created empty RefSpec is not suitable for use in most
	 * applications, as at least one field must be set to match a source name.
	 */
	public RefSpec() {
		matching = false;
		force = false;
		wildcard = false;
		srcName = Constants.HEAD;
		dstName = null;
		negative = false;
		allowMismatchedWildcards = RefSpec.WildcardMode.REQUIRE_MATCH;
	}

	/*
	 * Parse a ref specification for use during transport operations.
	 * <p>
	 * {@link RefSpec}s can be regular or negative, regular RefSpecs indicate
	 * what to include in transport operations while negative RefSpecs indicate
	 * what to exclude in fetch.
	 * <p>
	 * Negative {@link RefSpec}s can't be force, must have only source or
	 * destination. Wildcard patterns are also supported in negative RefSpecs
	 * but they can not go with {@code WildcardMode.REQUIRE_MATCH} because they
	 * are natually one to many mappings.
	 *
	 * <p>
	 * Specifications are typically one of the following forms:
	 * <ul>
	 * <li><code>refs/heads/master</code></li>
	 * <li><code>refs/heads/master:refs/remotes/origin/master</code></li>
	 * <li><code>refs/heads/*:refs/remotes/origin/*</code></li>
	 * <li><code>+refs/heads/master</code></li>
	 * <li><code>+refs/heads/master:refs/remotes/origin/master</code></li>
	 * <li><code>+refs/heads/*:refs/remotes/origin/*</code></li>
	 * <li><code>+refs/pull/&#42;/head:refs/remotes/origin/pr/*</code></li>
	 * <li><code>:refs/heads/master</code></li>
	 * </ul>
	 *
	 * If the wildcard mode allows mismatches, then these ref specs are also
	 * valid:
	 * <ul>
	 * <li><code>refs/heads/*</code></li>
	 * <li><code>refs/heads/*:refs/heads/master</code></li>
	 * </ul>
	 *
	 * Negative specifications are usually like:
	 * <ul>
	 * <li><code>^:refs/heads/master</code></li>
	 * <li><code>^refs/heads/*</code></li>
	 * </ul>
	 *
	 * @param spec
	 *            string describing the specification.
	 * @param mode
	 *            whether to allow a wildcard on one side without a wildcard on
	 *            the other.
	 * @throws java.lang.IllegalArgumentException
	 *             the specification is invalid.
	 * @since 4.5
	 */
	public RefSpec(string spec, RefSpec.WildcardMode mode) {
		this.allowMismatchedWildcards = mode;
		string s = spec;
		if (s.StartsWithOrdinal("^+") || s.StartsWithOrdinal("+^")) {
			//$NON-NLS-1$ //$NON-NLS-2$
			throw new System.ArgumentException(JGitText.Get().invalidNegativeAndForce);
		}
		if (s.StartsWithOrdinal("+")) {
			//$NON-NLS-1$
			force = true;
			s = s.Substring(1);
		}
		if (s.StartsWithOrdinal("^")) {
			//$NON-NLS-1$
			negative = true;
			s = s.Substring(1);
		}
		bool matchPushSpec = false;
		int c = s.LastIndexOfOrdinal(':');
		if (c == 0) {
			s = s.Substring(1);
			if (s.IsEmpty()) {
				matchPushSpec = true;
				wildcard = true;
				srcName = Constants.R_HEADS + '*';
				dstName = srcName;
			}
			else {
				if (IsWildcard(s)) {
					wildcard = true;
					if (mode == RefSpec.WildcardMode.REQUIRE_MATCH) {
						throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidWildcards, spec));
					}
				}
				dstName = CheckValid(s);
			}
		}
		else if (c > 0) {
			string src = s.SubstringTo(0, c);
			string dst = s.Substring(c + 1);
			if (IsWildcard(src) && IsWildcard(dst)) {
				// Both contain wildcard
				wildcard = true;
			}
			else if (IsWildcard(src) || IsWildcard(dst)) {
				wildcard = true;
				if (mode == RefSpec.WildcardMode.REQUIRE_MATCH) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidWildcards, spec));
				}
			}
			srcName = CheckValid(src);
			dstName = CheckValid(dst);
		}
		else {
			if (IsWildcard(s)) {
				if (mode == RefSpec.WildcardMode.REQUIRE_MATCH) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidWildcards, spec));
				}
				wildcard = true;
			}
			srcName = CheckValid(s);
		}
		// Negative refspecs must only have dstName or srcName.
		if (IsNegative()) {
			if (IsNullOrEmpty(srcName) && IsNullOrEmpty(dstName)) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidRefSpec, spec));
			}
			if (!IsNullOrEmpty(srcName) && !IsNullOrEmpty(dstName)) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidRefSpec, spec));
			}
			if (wildcard && mode == RefSpec.WildcardMode.REQUIRE_MATCH) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidRefSpec, spec));
			}
		}
		matching = matchPushSpec;
	}

	/*
	 * Parse a ref specification for use during transport operations.
	 * <p>
	 * Specifications are typically one of the following forms:
	 * <ul>
	 * <li><code>refs/heads/master</code></li>
	 * <li><code>refs/heads/master:refs/remotes/origin/master</code></li>
	 * <li><code>refs/heads/*:refs/remotes/origin/*</code></li>
	 * <li><code>+refs/heads/master</code></li>
	 * <li><code>+refs/heads/master:refs/remotes/origin/master</code></li>
	 * <li><code>+refs/heads/*:refs/remotes/origin/*</code></li>
	 * <li><code>+refs/pull/&#42;/head:refs/remotes/origin/pr/*</code></li>
	 * <li><code>:refs/heads/master</code></li>
	 * </ul>
	 *
	 * @param spec
	 *            string describing the specification.
	 * @throws java.lang.IllegalArgumentException
	 *             the specification is invalid.
	 */
	public RefSpec(string spec) : this(spec, spec.StartsWithOrdinal("^") ? RefSpec.WildcardMode.ALLOW_MISMATCH : RefSpec.WildcardMode.REQUIRE_MATCH) {
		//$NON-NLS-1$
	}

	private RefSpec(RefSpec p) {
		matching = false;
		force = p.IsForceUpdate();
		wildcard = p.IsWildcard();
		negative = p.IsNegative();
		srcName = p.GetSource();
		dstName = p.GetDestination();
		allowMismatchedWildcards = p.allowMismatchedWildcards;
	}

	/*
	 * Tells whether this {@link RefSpec} is the special "matching" RefSpec ":"
	 * for pushing.
	 *
	 * @return whether this is a "matching" RefSpec
	 * @since 6.1
	 */
	public virtual bool IsMatching() {
		return matching;
	}

	/*
	 * Check if this specification wants to forcefully update the destination.
	 *
	 * @return true if this specification asks for updates without merge tests.
	 */
	public virtual bool IsForceUpdate() {
		return force;
	}

	/*
	 * Create a new RefSpec with a different force update setting.
	 *
	 * @param forceUpdate
	 *            new value for force update in the returned instance.
	 * @return a new RefSpec with force update as specified.
	 */
	public virtual RefSpec SetForceUpdate(bool forceUpdate) {
		RefSpec r = new RefSpec(this);
		if (forceUpdate && IsNegative()) {
			throw new System.ArgumentException(JGitText.Get().invalidNegativeAndForce);
		}
		r.matching = matching;
		r.force = forceUpdate;
		return r;
	}

	/*
	 * Check if this specification is actually a wildcard pattern.
	 * <p>
	 * If this is a wildcard pattern then the source and destination names
	 * returned by {@link #getSource()} and {@link #getDestination()} will not
	 * be actual ref names, but instead will be patterns.
	 *
	 * @return true if this specification could match more than one ref.
	 */
	public virtual bool IsWildcard() {
		return wildcard;
	}

	/*
	 * Check if this specification is a negative one.
	 *
	 * @return true if this specification is negative.
	 * @since 6.2
	 */
	public virtual bool IsNegative() {
		return negative;
	}

	/*
	 * Get the source ref description.
	 * <p>
	 * During a fetch this is the name of the ref on the remote repository we
	 * are fetching from. During a push this is the name of the ref on the local
	 * repository we are pushing out from.
	 *
	 * @return name (or wildcard pattern) to match the source ref.
	 */
	public virtual string GetSource() {
		return srcName;
	}

	/*
	 * Create a new RefSpec with a different source name setting.
	 *
	 * @param source
	 *            new value for source in the returned instance.
	 * @return a new RefSpec with source as specified.
	 * @throws java.lang.IllegalStateException
	 *             There is already a destination configured, and the wildcard
	 *             status of the existing destination disagrees with the
	 *             wildcard status of the new source.
	 */
	public virtual RefSpec SetSource(string source) {
		RefSpec r = new RefSpec(this);
		r.srcName = CheckValid(source);
		if (IsWildcard(r.srcName) && r.dstName == null) {
			throw new System.InvalidOperationException(JGitText.Get().destinationIsNotAWildcard);
		}
		if (IsWildcard(r.srcName) != IsWildcard(r.dstName)) {
			throw new System.InvalidOperationException(JGitText.Get().sourceDestinationMustMatch);
		}
		return r;
	}

	/*
	 * Get the destination ref description.
	 * <p>
	 * During a fetch this is the local tracking branch that will be updated
	 * with the new ObjectId after fetching is complete. During a push this is
	 * the remote ref that will be updated by the remote's receive-pack process.
	 * <p>
	 * If null during a fetch no tracking branch should be updated and the
	 * ObjectId should be stored transiently in order to prepare a merge.
	 * <p>
	 * If null during a push, use {@link #getSource()} instead.
	 *
	 * @return name (or wildcard) pattern to match the destination ref.
	 */
	public virtual string GetDestination() {
		return dstName;
	}

	/*
	 * Create a new RefSpec with a different destination name setting.
	 *
	 * @param destination
	 *            new value for destination in the returned instance.
	 * @return a new RefSpec with destination as specified.
	 * @throws java.lang.IllegalStateException
	 *             There is already a source configured, and the wildcard status
	 *             of the existing source disagrees with the wildcard status of
	 *             the new destination.
	 */
	public virtual RefSpec SetDestination(string destination) {
		RefSpec r = new RefSpec(this);
		r.dstName = CheckValid(destination);
		if (IsWildcard(r.dstName) && r.srcName == null) {
			throw new System.InvalidOperationException(JGitText.Get().sourceIsNotAWildcard);
		}
		if (IsWildcard(r.srcName) != IsWildcard(r.dstName)) {
			throw new System.InvalidOperationException(JGitText.Get().sourceDestinationMustMatch);
		}
		return r;
	}

	/*
	 * Create a new RefSpec with a different source/destination name setting.
	 *
	 * @param source
	 *            new value for source in the returned instance.
	 * @param destination
	 *            new value for destination in the returned instance.
	 * @return a new RefSpec with destination as specified.
	 * @throws java.lang.IllegalArgumentException
	 *             The wildcard status of the new source disagrees with the
	 *             wildcard status of the new destination.
	 */
	public virtual RefSpec SetSourceDestination(string source, string destination) {
		if (IsWildcard(source) != IsWildcard(destination)) {
			throw new System.InvalidOperationException(JGitText.Get().sourceDestinationMustMatch);
		}
		RefSpec r = new RefSpec(this);
		r.wildcard = IsWildcard(source);
		r.srcName = source;
		r.dstName = destination;
		return r;
	}

	/*
	 * Does this specification's source description match the ref name?
	 *
	 * @param r
	 *            ref name that should be tested.
	 * @return true if the names match; false otherwise.
	 */
	public virtual bool MatchSource(string r) {
		return Match(r, GetSource());
	}

	/*
	 * Does this specification's source description match the ref?
	 *
	 * @param r
	 *            ref whose name should be tested.
	 * @return true if the names match; false otherwise.
	 */
	public virtual bool MatchSource(Ref r) {
		return Match(r.GetName(), GetSource());
	}

	/*
	 * Does this specification's destination description match the ref name?
	 *
	 * @param r
	 *            ref name that should be tested.
	 * @return true if the names match; false otherwise.
	 */
	public virtual bool MatchDestination(string r) {
		return Match(r, GetDestination());
	}

	/*
	 * Does this specification's destination description match the ref?
	 *
	 * @param r
	 *            ref whose name should be tested.
	 * @return true if the names match; false otherwise.
	 */
	public virtual bool MatchDestination(Ref r) {
		return Match(r.GetName(), GetDestination());
	}

	/*
	 * Expand this specification to exactly match a ref name.
	 * <p>
	 * Callers must first verify the passed ref name matches this specification,
	 * otherwise expansion results may be unpredictable.
	 *
	 * @param r
	 *            a ref name that matched our source specification. Could be a
	 *            wildcard also.
	 * @return a new specification expanded from provided ref name. Result
	 *         specification is wildcard if and only if provided ref name is
	 *         wildcard.
	 * @throws java.lang.IllegalStateException
	 *             when the RefSpec was constructed with wildcard mode that
	 *             doesn't require matching wildcards.
	 */
	public virtual RefSpec ExpandFromSource(string r) {
		if (allowMismatchedWildcards != RefSpec.WildcardMode.REQUIRE_MATCH) {
			throw new System.InvalidOperationException(JGitText.Get().invalidExpandWildcard);
		}
		return IsWildcard() ? (new RefSpec(this)).ExpandFromSourceImp(r) : this;
	}

	private RefSpec ExpandFromSourceImp(string name) {
		string psrc = srcName;
		string pdst = dstName;
		wildcard = false;
		srcName = name;
		dstName = ExpandWildcard(name, psrc, pdst);
		return this;
	}

	private static bool IsNullOrEmpty(string refName) {
		return refName == null || refName.IsEmpty();
	}

	/*
	 * Expand this specification to exactly match a ref.
	 * <p>
	 * Callers must first verify the passed ref matches this specification,
	 * otherwise expansion results may be unpredictable.
	 *
	 * @param r
	 *            a ref that matched our source specification. Could be a
	 *            wildcard also.
	 * @return a new specification expanded from provided ref name. Result
	 *         specification is wildcard if and only if provided ref name is
	 *         wildcard.
	 * @throws java.lang.IllegalStateException
	 *             when the RefSpec was constructed with wildcard mode that
	 *             doesn't require matching wildcards.
	 */
	public virtual RefSpec ExpandFromSource(Ref r) {
		return ExpandFromSource(r.GetName());
	}

	/*
	 * Expand this specification to exactly match a ref name.
	 * <p>
	 * Callers must first verify the passed ref name matches this specification,
	 * otherwise expansion results may be unpredictable.
	 *
	 * @param r
	 *            a ref name that matched our destination specification. Could
	 *            be a wildcard also.
	 * @return a new specification expanded from provided ref name. Result
	 *         specification is wildcard if and only if provided ref name is
	 *         wildcard.
	 * @throws java.lang.IllegalStateException
	 *             when the RefSpec was constructed with wildcard mode that
	 *             doesn't require matching wildcards.
	 */
	public virtual RefSpec ExpandFromDestination(string r) {
		if (allowMismatchedWildcards != RefSpec.WildcardMode.REQUIRE_MATCH) {
			throw new System.InvalidOperationException(JGitText.Get().invalidExpandWildcard);
		}
		return IsWildcard() ? (new RefSpec(this)).ExpandFromDstImp(r) : this;
	}

	private RefSpec ExpandFromDstImp(string name) {
		string psrc = srcName;
		string pdst = dstName;
		wildcard = false;
		srcName = ExpandWildcard(name, pdst, psrc);
		dstName = name;
		return this;
	}

	/*
	 * Expand this specification to exactly match a ref.
	 * <p>
	 * Callers must first verify the passed ref matches this specification,
	 * otherwise expansion results may be unpredictable.
	 *
	 * @param r
	 *            a ref that matched our destination specification.
	 * @return a new specification expanded from provided ref name. Result
	 *         specification is wildcard if and only if provided ref name is
	 *         wildcard.
	 * @throws java.lang.IllegalStateException
	 *             when the RefSpec was constructed with wildcard mode that
	 *             doesn't require matching wildcards.
	 */
	public virtual RefSpec ExpandFromDestination(Ref r) {
		return ExpandFromDestination(r.GetName());
	}

	private bool Match(string name, string s) {
		if (s == null) {
			return false;
		}
		if (IsWildcard(s)) {
			int wildcardIndex = s.IndexOfOrdinal('*');
			string prefix = s.SubstringTo(0, wildcardIndex);
			string suffix = s.Substring(wildcardIndex + 1);
			return name.Length > prefix.Length + suffix.Length && name.StartsWithOrdinal(prefix) && name.EndsWithOrdinal(suffix);
		}
		return name.Equals(s);
	}

	private static string ExpandWildcard(string name, string patternA, string patternB) {
		int a = patternA.IndexOfOrdinal('*');
		int trailingA = patternA.Length - (a + 1);
		int b = patternB.IndexOfOrdinal('*');
		string match = name.SubstringTo(a, name.Length - trailingA);
		return patternB.SubstringTo(0, b) + match + patternB.Substring(b + 1);
	}

	private static string CheckValid(string spec) {
		if (spec != null && !IsValid(spec)) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidRefSpec, spec));
		}
		return spec;
	}

	private static bool IsValid(string s) {
		if (s.StartsWithOrdinal("/")) {
			return false;
		}
		if (s.Contains("//")) {
			return false;
		}
		if (s.EndsWithOrdinal("/")) {
			return false;
		}
		int i = s.IndexOfOrdinal('*');
		if (i != -1) {
			if (s.IndexOfOrdinal('*', i + 1) > i) {
				return false;
			}
		}
		return true;
	}

	public override int GetHashCode() {
		int hc = 0;
		if (GetSource() != null) {
			hc = hc * 31 + GetSource().GetHashCode();
		}
		if (GetDestination() != null) {
			hc = hc * 31 + GetDestination().GetHashCode();
		}
		return hc;
	}

	public override bool Equals(object obj) {
		if (!(obj is RefSpec)) {
			return false;
		}
		RefSpec b = (RefSpec)obj;
		if (IsForceUpdate() != b.IsForceUpdate()) {
			return false;
		}
		if (IsNegative() != b.IsNegative()) {
			return false;
		}
		if (IsMatching()) {
			return b.IsMatching();
		}
		else if (b.IsMatching()) {
			return false;
		}
		return IsWildcard() == b.IsWildcard() && Objects.Equals(GetSource(), b.GetSource()) && Objects.Equals(GetDestination(), b.GetDestination());
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		if (IsForceUpdate()) {
			r.Append('+');
		}
		if (IsNegative()) {
			r.Append('^');
		}
		if (IsMatching()) {
			r.Append(':');
		}
		else {
			if (GetSource() != null) {
				r.Append(GetSource());
			}
			if (GetDestination() != null) {
				r.Append(':');
				r.Append(GetDestination());
			}
		}
		return r.ToString();
	}
}
