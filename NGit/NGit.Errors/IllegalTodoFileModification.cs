/*
 * Copyright (C) 2013, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>Attempt to modify a rebase-todo file in an unsupported way</summary>
public class IllegalTodoFileModification : System.Exception {
	/// <summary>Constructor for IllegalTodoFileModification</summary>
	/// <param name="msg">error message</param>
	public IllegalTodoFileModification(string msg) : base(msg) {
	}
}
