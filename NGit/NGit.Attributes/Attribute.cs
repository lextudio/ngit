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

/*
 * Represents an attribute.
 * <p>
 * According to the man page, an attribute can have the following states:
 * <ul>
 * <li>Set - represented by
 * {@link org.eclipse.jgit.attributes.Attribute.State#SET}</li>
 * <li>Unset - represented by
 * {@link org.eclipse.jgit.attributes.Attribute.State#UNSET}</li>
 * <li>Set to a value - represented by
 * {@link org.eclipse.jgit.attributes.Attribute.State#CUSTOM}</li>
 * <li>Unspecified - used to revert an attribute . This is crucial in order to
 * mark an attribute as unspecified in the attributes map and thus preventing
 * following (with lower priority) nodes from setting the attribute to a value
 * at all</li>
 * </ul>
 *
 * @since 3.7
 */
public sealed class Attribute {
	/*
	 * The attribute value state
	 * see also https://www.kernel.org/pub/software/scm/git/docs/gitattributes.html
	 */
	public class State : Sharpen.Enum {
		/* the attribute is set */
		public static readonly State SET = (State)new State().Init("SET", 0);

		/* the attribute is unset */
		public static readonly State UNSET = (State)new State().Init("UNSET", 1);

		/*
		 * the attribute appears as if it would not be defined at all
		 *
		 * @since 4.2
		 */
		public static readonly State UNSPECIFIED = (State)new State().Init("UNSPECIFIED", 2);

		/* the attribute is set to a custom value */
		public static readonly State CUSTOM = (State)new State().Init("CUSTOM", 3);

		private static readonly State[] values_ = { SET, UNSET, UNSPECIFIED, CUSTOM };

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

	/*
	 * Creates a new instance
	 *
	 * @param key
	 *            the attribute key. Should not be <code>null</code>.
	 * @param state
	 *            the attribute state. It should be either
	 *            {@link org.eclipse.jgit.attributes.Attribute.State#SET} or
	 *            {@link org.eclipse.jgit.attributes.Attribute.State#UNSET}. In
	 *            order to create a custom value attribute prefer the use of
	 *            {@link #Attribute(String, String)} constructor.
	 */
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

	/*
	 * Creates a new instance.
	 *
	 * @param key
	 *            the attribute key. Should not be <code>null</code>.
	 * @param value
	 *            the custom attribute value
	 */
	public Attribute(string key, string value) : this(key, Attribute.State.CUSTOM, value) {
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

	/*
	 * Get key
	 *
	 * @return the attribute key (never returns <code>null</code>)
	 */
	public string GetKey() {
		return key;
	}

	/*
	 * Return the state.
	 *
	 * @return the state (never returns <code>null</code>)
	 */
	public Attribute.State GetState() {
		return state;
	}

	/*
	 * Get value
	 *
	 * @return the attribute value (may be <code>null</code>)
	 */
	public string GetValue() {
		return value;
	}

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
