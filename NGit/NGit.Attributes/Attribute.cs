/*
 * Copyright (C) 2010, Marc Strapetz <marc.strapetz@syntevo.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Attributes;

using Sharpen;

/// <summary>Represents an attribute.</summary>
/// <remarks>
/// <para>
/// According to the man page, an attribute can have the following states:
/// </para><list type="bullet">
/// <item><description>Set - represented by
/// <see cref="Attribute.State.Set"/></description></item>
/// <item><description>Unset - represented by
/// <see cref="Attribute.State.Unset"/></description></item>
/// <item><description>Set to a value - represented by
/// <see cref="Attribute.State.Custom"/></description></item>
/// <item><description>Unspecified - used to revert an attribute . This is crucial in order to
/// mark an attribute as unspecified in the attributes map and thus preventing
/// following (with lower priority) nodes from setting the attribute to a value
/// at all</description></item>
/// </list>
/// </remarks>
public sealed class Attribute {
	/// <summary>
	/// The attribute value state
	/// see also https://www.kernel.org/pub/software/scm/git/docs/gitattributes.html
	/// </summary>
	public class State : Sharpen.Enum {
		/// <summary>the attribute is set</summary>
		[Sharpen.JavaName("SET")] public static readonly State Set = (State)new State().Init("SET", 0);

		/// <summary>the attribute is unset</summary>
		[Sharpen.JavaName("UNSET")] public static readonly State Unset = (State)new State().Init("UNSET", 1);

		/// <summary>the attribute appears as if it would not be defined at all</summary>
		[Sharpen.JavaName("UNSPECIFIED")] public static readonly State Unspecified = (State)new State().Init("UNSPECIFIED", 2);

		/// <summary>the attribute is set to a custom value</summary>
		[Sharpen.JavaName("CUSTOM")] public static readonly State Custom = (State)new State().Init("CUSTOM", 3);

		private static readonly State[] values_ = { Set, Unset, Unspecified, Custom };

		public static State[] Values() {
			return (State[])values_.Clone();
		}

		public static State ValueOf(string name) {
			return (State)Sharpen.Enum.ValueOf(typeof(State), name);
		}
	}

	private readonly string key;

	private readonly Attribute.State state;

	private readonly string value;

	/// <summary>Creates a new instance</summary>
	/// <param name="key">the attribute key. Should not be <c>null</c>.</param>
	/// <param name="state">
	/// the attribute state. It should be either
	///            <see cref="Attribute.State.Set"/> or
	///            <see cref="Attribute.State.Unset"/>. In
	///            order to create a custom value attribute prefer the use of
	///            <see cref="Attribute"/> constructor.
	/// </param>
	public Attribute(string key, Attribute.State state) : this(key, state, null) {
	}

	private Attribute(string key, Attribute.State state, string value) {
		if (key == null) {
			throw new System.NullReferenceException("The key of an attribute should not be null");
		}
		//$NON-NLS-1$
		if (state == null) {
			throw new System.NullReferenceException("The state of an attribute should not be null");
		}
		//$NON-NLS-1$
		this.key = key;
		this.state = state;
		this.value = value;
	}

	/// <summary>Creates a new instance.</summary>
	/// <param name="key">the attribute key. Should not be <c>null</c>.</param>
	/// <param name="value">the custom attribute value</param>
	public Attribute(string key, string value) : this(key, Attribute.State.Custom, value) {
	}

	public override bool Equals(object obj) {
		if ((object)this == (object)obj) {
			return true;
		}
		if (!(obj is Attribute)) {
			return false;
		}
		Attribute other = (Attribute)obj;
		if (!key.Equals(other.key)) {
			return false;
		}
		if (state != other.state) {
			return false;
		}
		if (value == null) {
			if (other.value != null) {
				return false;
			}
		}
		else if (!value.Equals(other.value)) {
			return false;
		}
		return true;
	}

	/// <summary>Get key</summary>
	/// <value>the attribute key (never returns <c>null</c>)</value>
	public string Key => key;

	/// <summary>Return the state.</summary>
	/// <returns>the state (never returns <c>null</c>)</returns>
	public Attribute.State GetState() {
		return state;
	}

	/// <summary>Get value</summary>
	/// <value>the attribute value (may be <c>null</c>)</value>
	public string Value => value;

	public override int GetHashCode() {
		int prime = 31;
		int result = 1;
		result = prime * result + key.GetHashCode();
		result = prime * result + state.GetHashCode();
		result = prime * result + ((value == null) ? 0 : value.GetHashCode());
		return result;
	}

	public override string ToString() {
		switch (state.Ordinal()) {
		case 0 /* SET */:
			return key;
		case 1 /* UNSET */:
			return "-" + key;
		//$NON-NLS-1$
		case 2 /* UNSPECIFIED */:
			return "!" + key;
		//$NON-NLS-1$
		case 3 /* CUSTOM */:
		default:
			return key + "=" + value;
			//$NON-NLS-1$
		}
	}
}
