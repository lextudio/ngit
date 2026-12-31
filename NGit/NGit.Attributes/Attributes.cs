/*
 * Copyright (C) 2015, Ivan Motsch <ivan.motsch@bsiag.com>,
 * Copyright (C) 2017, Obeo (mathieu.cartaud@obeo.fr)
 *
 * This program and the accompanying materials are made available
 * under the terms of the Eclipse Distribution License v1.0 which
 * accompanies this distribution, is reproduced below, and is
 * available at http://www.eclipse.org/org/documents/edl-v10.php
 *
 * All rights reserved.
 *
 * Redistribution and use in source and binary forms, with or
 * without modification, are permitted provided that the following
 * conditions are met:
 *
 * - Redistributions of source code must retain the above copyright
 *   notice, this list of conditions and the following disclaimer.
 *
 * - Redistributions in binary form must reproduce the above
 *   copyright notice, this list of conditions and the following
 *   disclaimer in the documentation and/or other materials provided
 *   with the distribution.
 *
 * - Neither the name of the Eclipse Foundation, Inc. nor the
 *   names of its contributors may be used to endorse or promote
 *   products derived from this software without specific prior
 *   written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
 * OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT
 * NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
 * LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
 * CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT,
 * STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF
 * ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
 */
namespace NGit.Attributes;

using Sharpen;
using Constants = NGit.Constants;

/// <summary>Represents a set of attributes for a path</summary>
public sealed class Attributes {
	private readonly Map<string, Attribute> map = new LinkedHashMap<string, Attribute>();

	/// <summary>Creates a new instance</summary>
	/// <param name="attributes">a <see cref="Attribute"/></param>
	public Attributes(params Attribute[] attributes) {
		if (attributes != null) {
			foreach (Attribute a in attributes) {
				Put(a);
			}
		}
	}

	/// <summary>Whether the set of attributes is empty</summary>
	/// <returns>true if the set does not contain any attributes</returns>
	public bool IsEmpty() {
		return map.IsEmpty();
	}

	/// <summary>Get the attribute with the given key</summary>
	/// <param name="key">a <c>java.lang.String</c> object.</param>
	/// <returns>the attribute or null</returns>
	public Attribute Get(string key) {
		return map.Get(key);
	}

	/// <summary>Get all attributes</summary>
	/// <value>all attributes</value>
	public Collection<Attribute> All => new ArrayList<Attribute>(map.Values());

	/// <summary>Put an attribute</summary>
	/// <param name="a">an <see cref="Attribute"/></param>
	public void Put(Attribute a) {
		map.Put(a.Key, a);
	}

	/// <summary>Remove attribute with given key</summary>
	/// <param name="key">an attribute name</param>
	public void Remove(string key) {
		map.Remove(key);
	}

	/// <summary>Whether there is an attribute with this key</summary>
	/// <param name="key">key of an attribute</param>
	/// <returns>
	/// true if the <see cref="Attributes"/>
	///         contains this key
	/// </returns>
	public bool ContainsKey(string key) {
		return map.ContainsKey(key);
	}

	/// <summary>Return the state.</summary>
	/// <param name="key">key of an attribute</param>
	/// <returns>the state (never returns <c>null</c>)</returns>
	public Attribute.State GetState(string key) {
		Attribute a = map.Get(key);
		return a != null ? a.GetState() : Attribute.State.UNSPECIFIED;
	}

	/// <summary>Whether the attribute is set</summary>
	/// <param name="key">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// true if the key is
	///         <see cref="Attribute.State.SET"/>, false in
	///         all other cases
	/// </returns>
	public bool IsSet(string key) {
		return (GetState(key) == Attribute.State.SET);
	}

	/// <summary>Whether the attribute is unset</summary>
	/// <param name="key">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// true if the key is
	///         <see cref="Attribute.State.UNSET"/>, false
	///         in all other cases
	/// </returns>
	public bool IsUnset(string key) {
		return (GetState(key) == Attribute.State.UNSET);
	}

	/// <summary>Whether the attribute with the given key is unspecified</summary>
	/// <param name="key">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// true if the key is
	///         <see cref="Attribute.State.UNSPECIFIED"/>,
	///         false in all other cases
	/// </returns>
	public bool IsUnspecified(string key) {
		return (GetState(key) == Attribute.State.UNSPECIFIED);
	}

	/// <summary>Is this a custom attribute</summary>
	/// <param name="key">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// true if the key is
	///         <see cref="Attribute.State.CUSTOM"/>, false
	///         in all other cases see <see cref="Attributes.GetValue"/> for the value of
	///         the key
	/// </returns>
	public bool IsCustom(string key) {
		return (GetState(key) == Attribute.State.CUSTOM);
	}

	/// <summary>Get attribute value</summary>
	/// <param name="key">an attribute key</param>
	/// <returns>the attribute value (may be <c>null</c>)</returns>
	public string GetValue(string key) {
		Attribute a = map.Get(key);
		return a != null ? a.Value : null;
	}

	/// <summary>
	/// Test if the given attributes implies to handle the related entry as a
	/// binary file (i.e. if the entry has an -merge or a merge=binary attribute)
	/// or if it can be content merged.
	/// </summary>
	/// <returns>
	/// <c>true</c> if the entry can be content merged,
	///         <c>false</c> otherwise
	/// </returns>
	public bool CanBeContentMerged() {
		if (IsUnset(Constants.ATTR_MERGE)) {
			return false;
		}
		else if (IsCustom(Constants.ATTR_MERGE) && GetValue(Constants.ATTR_MERGE).Equals(Constants.ATTR_BUILTIN_BINARY_MERGER)) {
			return false;
		}
		return true;
	}

	public override string ToString() {
		StringBuilder buf = new StringBuilder();
		buf.Append(this.GetType().GetSimpleName());
		buf.Append("[");
		//$NON-NLS-1$
		buf.Append(" ");
		//$NON-NLS-1$
		foreach (Attribute a in map.Values()) {
			buf.Append(a.ToString());
			buf.Append(" ");
			//$NON-NLS-1$
		}
		buf.Append("]");
		//$NON-NLS-1$
		return buf.ToString();
	}

	public override int GetHashCode() {
		return map.GetHashCode();
	}

	public override bool Equals(object obj) {
		if ((object)this == (object)obj) {
			return true;
		}
		if (!(obj is Attributes)) {
			return false;
		}
		Attributes other = (Attributes)obj;
		return this.map.Equals(other.map);
	}
}
