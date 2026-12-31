/*
 * Copyright (C) 2010, 2020 Mathias Kinzler <mathias.kinzler@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api.Errors;

using Sharpen;
using IRef = NGit.IRef;
using RefUpdate = NGit.RefUpdate;

/// <summary>
/// Thrown when trying to create a <see cref="IRef"/> with the same
/// name as an existing one
/// </summary>
public class RefAlreadyExistsException : GitAPIException {
	private readonly RefUpdate.Result updateResult;

	/// <summary>Creates a new instance with the given message.</summary>
	/// <param name="message">error message</param>
	public RefAlreadyExistsException(string message) : this(message, null) {
	}

	/// <summary>Constructor for RefAlreadyExistsException</summary>
	/// <param name="message">error message</param>
	/// <param name="updateResult">that caused the exception; may be <c>null</c></param>
	public RefAlreadyExistsException(string message, RefUpdate.Result updateResult) : base(message) {
		this.updateResult = updateResult;
	}

	/// <summary>Retrieves the <see cref="RefUpdate.Result">RefUpdate.Result</see> that caused the exception.</summary>
	/// <value>the <see cref="RefUpdate.Result">RefUpdate.Result</see> or <c>null</c> if unknown</value>
	public virtual RefUpdate.Result UpdateResult => updateResult;
}
