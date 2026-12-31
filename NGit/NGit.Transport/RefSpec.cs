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
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;

/// <summary>Describes how refs in one repository copy into another repository.</summary>
/// <remarks>
/// A ref specification provides matching support and limited rules to rewrite a
/// reference in one repository to another reference in another repository.
/// </remarks>
public class RefSpec {
	/// <summary>
	/// Suffix for wildcard ref spec component, that indicate matching all refs
	/// with specified prefix.
	/// </summary>
	[Sharpen.JavaName("WILDCARD_SUFFIX")] public const string WildcardSuffix = "/*";

	//$NON-NLS-1$
	/// <summary>Check whether provided string is a wildcard ref spec component.</summary>
	/// <param name="s">ref spec component - string to test. Can be null.</param>
	/// <returns>true if provided string is a wildcard ref spec component.</returns>
	public static bool IsWildcard(string s) {
		return s != null && s.Contains("*");
		//$NON-NLS-1$
	}

	/// <summary>Does this specification ask for forced updated (rewind/reset)?</summary>
	private bool force;

	/// <summary>Is this specification actually a wildcard match?</summary>
	private bool wildcard;

	/// <summary>Is this the special ":" RefSpec?</summary>
	private bool matching;

	/// <summary>Is this a negative refspec.</summary>
	private bool negative;

	/// <summary>How strict to be about wildcards.</summary>
	public class WildcardMode : Sharpen.Enum {
		/// <summary>
		/// Reject refspecs with an asterisk on the source side and not the
		/// destination side or vice versa. This is the mode used by FetchCommand
		/// and PushCommand to create a one-to-one mapping between source and
		/// destination refs.
		/// </summary>
		[Sharpen.JavaName("REQUIRE_MATCH")] public static readonly WildcardMode RequireMatch = (WildcardMode)new WildcardMode().Init("REQUIRE_MATCH", 0);

		/// <summary>
		/// Allow refspecs with an asterisk on only one side. This can create a
		/// many-to-one mapping between source and destination refs, so
		/// expandFromSource and expandFromDestination are not usable in this
		/// mode.
		/// </summary>
		[Sharpen.JavaName("ALLOW_MISMATCH")] public static readonly WildcardMode AllowMismatch = (WildcardMode)new WildcardMode().Init("ALLOW_MISMATCH", 1);

		private static readonly WildcardMode[] values_ = { RequireMatch, AllowMismatch };

		public static WildcardMode[] Values() {
			return (WildcardMode[])values_.Clone();
		}

		public static WildcardMode ValueOf(string name) {
			return (WildcardMode)Sharpen.Enum.ValueOf(typeof(WildcardMode), name);
		}
	}

	/// <summary>Whether a wildcard is allowed on one side but not the other.</summary>
	private RefSpec.WildcardMode allowMismatchedWildcards;

	/// <summary>Name of the ref(s) we would copy from.</summary>
	private string srcName;

	/// <summary>Name of the ref(s) we would copy into.</summary>
	private string dstName;

	/// <summary>Construct an empty RefSpec.</summary>
	/// <remarks>
	/// A newly created empty RefSpec is not suitable for use in most
	/// applications, as at least one field must be set to match a source name.
	/// </remarks>
	public RefSpec() {
		matching = false;
		force = false;
		wildcard = false;
		srcName = Constants.Head;
		dstName = null;
		negative = false;
		allowMismatchedWildcards = RefSpec.WildcardMode.RequireMatch;
	}

	/// <summary>Parse a ref specification for use during transport operations.</summary>
	/// <param name="spec">string describing the specification.</param>
	/// <param name="mode">
	/// whether to allow a wildcard on one side without a wildcard on
	///            the other.
	/// </param>
	/// <exception cref="System.ArgumentException">the specification is invalid.</exception>
	/// <remarks>
	/// <para>
	/// <see cref="RefSpec"/>s can be regular or negative, regular RefSpecs indicate
	/// what to include in transport operations while negative RefSpecs indicate
	/// what to exclude in fetch.
	/// </para><para>
	/// Negative <see cref="RefSpec"/>s can't be force, must have only source or
	/// destination. Wildcard patterns are also supported in negative RefSpecs
	/// but they can not go with <c>WildcardMode.REQUIRE_MATCH</c> because they
	/// are natually one to many mappings.
	///
	/// </para><para>
	/// Specifications are typically one of the following forms:
	/// </para><list type="bullet">
	/// <item><description><c>refs/heads/master</c></description></item>
	/// <item><description><c>refs/heads/master:refs/remotes/origin/master</c></description></item>
	/// <item><description><c>refs/heads/*:refs/remotes/origin/*</c></description></item>
	/// <item><description><c>+refs/heads/master</c></description></item>
	/// <item><description><c>+refs/heads/master:refs/remotes/origin/master</c></description></item>
	/// <item><description><c>+refs/heads/*:refs/remotes/origin/*</c></description></item>
	/// <item><description><c>+refs/pull/&#42;/head:refs/remotes/origin/pr/*</c></description></item>
	/// <item><description><c>:refs/heads/master</c></description></item>
	/// </list>
	///
	/// If the wildcard mode allows mismatches, then these ref specs are also
	/// valid:
	/// <list type="bullet">
	/// <item><description><c>refs/heads/*</c></description></item>
	/// <item><description><c>refs/heads/*:refs/heads/master</c></description></item>
	/// </list>
	///
	/// Negative specifications are usually like:
	/// <list type="bullet">
	/// <item><description><c>^:refs/heads/master</c></description></item>
	/// <item><description><c>^refs/heads/*</c></description></item>
	/// </list>
	/// </remarks>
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
				srcName = Constants.RHeads + '*';
				dstName = srcName;
			}
			else {
				if (IsWildcard(s)) {
					wildcard = true;
					if (mode == RefSpec.WildcardMode.RequireMatch) {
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
				if (mode == RefSpec.WildcardMode.RequireMatch) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidWildcards, spec));
				}
			}
			srcName = CheckValid(src);
			dstName = CheckValid(dst);
		}
		else {
			if (IsWildcard(s)) {
				if (mode == RefSpec.WildcardMode.RequireMatch) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidWildcards, spec));
				}
				wildcard = true;
			}
			srcName = CheckValid(s);
		}
		// Negative refspecs must only have dstName or srcName.
		if (IsNegative) {
			if (IsNullOrEmpty(srcName) && IsNullOrEmpty(dstName)) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidRefSpec, spec));
			}
			if (!IsNullOrEmpty(srcName) && !IsNullOrEmpty(dstName)) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidRefSpec, spec));
			}
			if (wildcard && mode == RefSpec.WildcardMode.RequireMatch) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidRefSpec, spec));
			}
		}
		matching = matchPushSpec;
	}

	/// <summary>Parse a ref specification for use during transport operations.</summary>
	/// <param name="spec">string describing the specification.</param>
	/// <exception cref="System.ArgumentException">the specification is invalid.</exception>
	/// <remarks>
	/// <para>
	/// Specifications are typically one of the following forms:
	/// </para><list type="bullet">
	/// <item><description><c>refs/heads/master</c></description></item>
	/// <item><description><c>refs/heads/master:refs/remotes/origin/master</c></description></item>
	/// <item><description><c>refs/heads/*:refs/remotes/origin/*</c></description></item>
	/// <item><description><c>+refs/heads/master</c></description></item>
	/// <item><description><c>+refs/heads/master:refs/remotes/origin/master</c></description></item>
	/// <item><description><c>+refs/heads/*:refs/remotes/origin/*</c></description></item>
	/// <item><description><c>+refs/pull/&#42;/head:refs/remotes/origin/pr/*</c></description></item>
	/// <item><description><c>:refs/heads/master</c></description></item>
	/// </list>
	/// </remarks>
	public RefSpec(string spec) : this(spec, spec.StartsWithOrdinal("^") ? RefSpec.WildcardMode.AllowMismatch : RefSpec.WildcardMode.RequireMatch) {
		//$NON-NLS-1$
	}

	private RefSpec(RefSpec p) {
		matching = false;
		force = p.IsForceUpdate;
		wildcard = p.IsWildcard();
		negative = p.IsNegative;
		srcName = p.Source;
		dstName = p.Destination;
		allowMismatchedWildcards = p.allowMismatchedWildcards;
	}

	/// <summary>
	/// Tells whether this <see cref="RefSpec"/> is the special "matching" RefSpec ":"
	/// for pushing.
	/// </summary>
	/// <value>whether this is a "matching" RefSpec</value>
	public virtual bool IsMatching => matching;

	/// <summary>Check if this specification wants to forcefully update the destination.</summary>
	/// <value>true if this specification asks for updates without merge tests.</value>
	public virtual bool IsForceUpdate => force;

	/// <summary>Create a new RefSpec with a different force update setting.</summary>
	/// <param name="forceUpdate">new value for force update in the returned instance.</param>
	/// <returns>a new RefSpec with force update as specified.</returns>
	public virtual RefSpec SetForceUpdate(bool forceUpdate) {
		RefSpec r = new RefSpec(this);
		if (forceUpdate && IsNegative) {
			throw new System.ArgumentException(JGitText.Get().invalidNegativeAndForce);
		}
		r.matching = matching;
		r.force = forceUpdate;
		return r;
	}

	/// <summary>Check if this specification is actually a wildcard pattern.</summary>
	/// <returns>true if this specification could match more than one ref.</returns>
	/// <remarks>
	/// If this is a wildcard pattern then the source and destination names
	/// returned by <see cref="RefSpec.Source"/> and <see cref="RefSpec.Destination"/> will not
	/// be actual ref names, but instead will be patterns.
	/// </remarks>
	public virtual bool IsWildcard() {
		return wildcard;
	}

	/// <summary>Check if this specification is a negative one.</summary>
	/// <value>true if this specification is negative.</value>
	public virtual bool IsNegative => negative;

	/// <summary>Get the source ref description.</summary>
	/// <value>name (or wildcard pattern) to match the source ref.</value>
	/// <remarks>
	/// During a fetch this is the name of the ref on the remote repository we
	/// are fetching from. During a push this is the name of the ref on the local
	/// repository we are pushing out from.
	/// </remarks>
	public virtual string Source => srcName;

	/// <summary>Create a new RefSpec with a different source name setting.</summary>
	/// <param name="source">new value for source in the returned instance.</param>
	/// <returns>a new RefSpec with source as specified.</returns>
	/// <exception cref="System.InvalidOperationException">
	/// There is already a destination configured, and the wildcard
	///             status of the existing destination disagrees with the
	///             wildcard status of the new source.
	/// </exception>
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

	/// <summary>Get the destination ref description.</summary>
	/// <value>name (or wildcard) pattern to match the destination ref.</value>
	/// <remarks>
	/// <para>
	/// During a fetch this is the local tracking branch that will be updated
	/// with the new ObjectId after fetching is complete. During a push this is
	/// the remote ref that will be updated by the remote's receive-pack process.
	/// </para><para>
	/// If null during a fetch no tracking branch should be updated and the
	/// ObjectId should be stored transiently in order to prepare a merge.
	/// </para><para>
	/// If null during a push, use <see cref="RefSpec.Source"/> instead.</para>
	/// </remarks>
	public virtual string Destination => dstName;

	/// <summary>Create a new RefSpec with a different destination name setting.</summary>
	/// <param name="destination">new value for destination in the returned instance.</param>
	/// <returns>a new RefSpec with destination as specified.</returns>
	/// <exception cref="System.InvalidOperationException">
	/// There is already a source configured, and the wildcard status
	///             of the existing source disagrees with the wildcard status of
	///             the new destination.
	/// </exception>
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

	/// <summary>Create a new RefSpec with a different source/destination name setting.</summary>
	/// <param name="source">new value for source in the returned instance.</param>
	/// <param name="destination">new value for destination in the returned instance.</param>
	/// <returns>a new RefSpec with destination as specified.</returns>
	/// <exception cref="System.ArgumentException">
	/// The wildcard status of the new source disagrees with the
	///             wildcard status of the new destination.
	/// </exception>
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

	/// <summary>Does this specification's source description match the ref name?</summary>
	/// <param name="r">ref name that should be tested.</param>
	/// <returns>true if the names match; false otherwise.</returns>
	public virtual bool MatchSource(string r) {
		return Match(r, Source);
	}

	/// <summary>Does this specification's source description match the ref?</summary>
	/// <param name="r">ref whose name should be tested.</param>
	/// <returns>true if the names match; false otherwise.</returns>
	public virtual bool MatchSource(IRef r) {
		return Match(r.Name, Source);
	}

	/// <summary>Does this specification's destination description match the ref name?</summary>
	/// <param name="r">ref name that should be tested.</param>
	/// <returns>true if the names match; false otherwise.</returns>
	public virtual bool MatchDestination(string r) {
		return Match(r, Destination);
	}

	/// <summary>Does this specification's destination description match the ref?</summary>
	/// <param name="r">ref whose name should be tested.</param>
	/// <returns>true if the names match; false otherwise.</returns>
	public virtual bool MatchDestination(IRef r) {
		return Match(r.Name, Destination);
	}

	/// <summary>Expand this specification to exactly match a ref name.</summary>
	/// <param name="r">
	/// a ref name that matched our source specification. Could be a
	///            wildcard also.
	/// </param>
	/// <returns>
	/// a new specification expanded from provided ref name. Result
	///         specification is wildcard if and only if provided ref name is
	///         wildcard.
	/// </returns>
	/// <exception cref="System.InvalidOperationException">
	/// when the RefSpec was constructed with wildcard mode that
	///             doesn't require matching wildcards.
	/// </exception>
	/// <remarks>
	/// Callers must first verify the passed ref name matches this specification,
	/// otherwise expansion results may be unpredictable.
	/// </remarks>
	public virtual RefSpec ExpandFromSource(string r) {
		if (allowMismatchedWildcards != RefSpec.WildcardMode.RequireMatch) {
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

	/// <summary>Expand this specification to exactly match a ref.</summary>
	/// <param name="r">
	/// a ref that matched our source specification. Could be a
	///            wildcard also.
	/// </param>
	/// <returns>
	/// a new specification expanded from provided ref name. Result
	///         specification is wildcard if and only if provided ref name is
	///         wildcard.
	/// </returns>
	/// <exception cref="System.InvalidOperationException">
	/// when the RefSpec was constructed with wildcard mode that
	///             doesn't require matching wildcards.
	/// </exception>
	/// <remarks>
	/// Callers must first verify the passed ref matches this specification,
	/// otherwise expansion results may be unpredictable.
	/// </remarks>
	public virtual RefSpec ExpandFromSource(IRef r) {
		return ExpandFromSource(r.Name);
	}

	/// <summary>Expand this specification to exactly match a ref name.</summary>
	/// <param name="r">
	/// a ref name that matched our destination specification. Could
	///            be a wildcard also.
	/// </param>
	/// <returns>
	/// a new specification expanded from provided ref name. Result
	///         specification is wildcard if and only if provided ref name is
	///         wildcard.
	/// </returns>
	/// <exception cref="System.InvalidOperationException">
	/// when the RefSpec was constructed with wildcard mode that
	///             doesn't require matching wildcards.
	/// </exception>
	/// <remarks>
	/// Callers must first verify the passed ref name matches this specification,
	/// otherwise expansion results may be unpredictable.
	/// </remarks>
	public virtual RefSpec ExpandFromDestination(string r) {
		if (allowMismatchedWildcards != RefSpec.WildcardMode.RequireMatch) {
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

	/// <summary>Expand this specification to exactly match a ref.</summary>
	/// <param name="r">a ref that matched our destination specification.</param>
	/// <returns>
	/// a new specification expanded from provided ref name. Result
	///         specification is wildcard if and only if provided ref name is
	///         wildcard.
	/// </returns>
	/// <exception cref="System.InvalidOperationException">
	/// when the RefSpec was constructed with wildcard mode that
	///             doesn't require matching wildcards.
	/// </exception>
	/// <remarks>
	/// Callers must first verify the passed ref matches this specification,
	/// otherwise expansion results may be unpredictable.
	/// </remarks>
	public virtual RefSpec ExpandFromDestination(IRef r) {
		return ExpandFromDestination(r.Name);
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
		if (Source != null) {
			hc = hc * 31 + Source.GetHashCode();
		}
		if (Destination != null) {
			hc = hc * 31 + Destination.GetHashCode();
		}
		return hc;
	}

	public override bool Equals(object obj) {
		if (!(obj is RefSpec)) {
			return false;
		}
		RefSpec b = (RefSpec)obj;
		if (IsForceUpdate != b.IsForceUpdate) {
			return false;
		}
		if (IsNegative != b.IsNegative) {
			return false;
		}
		if (IsMatching) {
			return b.IsMatching;
		}
		else if (b.IsMatching) {
			return false;
		}
		return IsWildcard() == b.IsWildcard() && Objects.Equals(Source, b.Source) && Objects.Equals(Destination, b.Destination);
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		if (IsForceUpdate) {
			r.Append('+');
		}
		if (IsNegative) {
			r.Append('^');
		}
		if (IsMatching) {
			r.Append(':');
		}
		else {
			if (Source != null) {
				r.Append(Source);
			}
			if (Destination != null) {
				r.Append(':');
				r.Append(Destination);
			}
		}
		return r.ToString();
	}
}
