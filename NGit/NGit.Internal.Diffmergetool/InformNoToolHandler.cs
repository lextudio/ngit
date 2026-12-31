/*
 * Copyright (C) 2018-2019, Tim Neumann <Tim.Neumann@advantest.com>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Diffmergetool;

using Sharpen;

/// <summary>
/// A handler for when the diff/merge tool manager wants to inform the user that
/// no tool has been configured and one of the default tools will be used.
/// </summary>
[Sharpen.JavaName("InformNoToolHandler")]
public interface IInformNoToolHandler {
	/// <summary>
	/// Inform the user, that no tool is configured and that one of the given
	/// tools is used.
	/// </summary>
	/// <param name="toolNames">The tools which are tried</param>
	void Inform(List<string> toolNames);
}

public sealed class InformNoToolHandlerLambda(System.Action<List<string>> body) : IInformNoToolHandler {
	public void Inform(List<string> a0) {
		body(a0);
	}
}
