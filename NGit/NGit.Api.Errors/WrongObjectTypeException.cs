/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api.Errors;

using Sharpen;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;

/// <summary>A given object is not of an expected object type.</summary>
public class WrongObjectTypeException : GitAPIException {
	private string name;

	private int type;

	/// <summary>
	/// Construct a <see cref="WrongObjectTypeException"/> for the specified object id,
	/// giving the expected type.
	/// </summary>
	/// <param name="id"><see cref="global::NGit.ObjectId"/> of the object with the unexpected type</param>
	/// <param name="type">
	/// expected object type code; see
	///            <see cref="Constants"/><c>.OBJ_*</c>.
	/// </param>
	public WrongObjectTypeException(global::NGit.ObjectId id, int type) : base(MessageFormat.Format(JGitText.Get().objectIsNotA, id.Name(), Constants.TypeString(type))) {
		this.name = id.Name();
		this.type = type;
	}

	/// <summary>Retrieves the name (SHA-1) of the object.</summary>
	/// <value>the name</value>
	public virtual string ObjectId => name;

	/// <summary>Retrieves the expected type code. See <see cref="Constants"/><c>.OBJ_*</c>.</summary>
	/// <value>the type code</value>
	public virtual int ExpectedType => type;
}
