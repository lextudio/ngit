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
/// A handler for when the diff/merge tool manager wants to prompt the user
/// whether to continue
/// </summary>
[Sharpen.JavaName("PromptContinueHandler")]
public interface IPromptContinueHandler {
	/// <summary>
	/// Prompt the user whether to continue with the next file by opening a given
	/// tool.
	/// </summary>
	/// <param name="toolName">The name of the tool to open</param>
	/// <returns>Whether the user wants to continue</returns>
	bool Prompt(string toolName);
}

public sealed class PromptContinueHandlerLambda(System.Func<string, bool> body) : IPromptContinueHandler {
	public bool Prompt(string a0) {
		return body(a0);
	}
}
