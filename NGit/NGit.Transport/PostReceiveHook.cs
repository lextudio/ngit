/*
 * Copyright (C) 2008, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>
/// Hook invoked by <see cref="ReceivePack"/> after all
/// updates are executed.
/// </summary>
/// <remarks>
/// <para>
/// The hook is called after all commands have been processed. Only commands with
/// a status of <see cref="ReceiveCommand.Result.Ok"/> are
/// passed into the hook. To get all commands within the hook, see
/// <see cref="ReceivePack.AllCommands"/>.
/// </para><para>
/// Any post-receive hook implementation should not update the status of a
/// command, as the command has already completed or failed, and the status has
/// already been returned to the client.
/// </para><para>
/// Hooks should execute quickly, as they block the server and the client from
/// completing the connection.</para>
/// </remarks>
[Sharpen.JavaName("PostReceiveHook")]
public interface IPostReceiveHook {
	/// <summary>A simple no-op hook.</summary>
	[Sharpen.JavaName("NULL")] public static readonly IPostReceiveHook Null = new PostReceiveHookLambda((rp, commands) => {
		// Do nothing.
	});

	/// <summary>Invoked after all commands are executed and status has been returned.</summary>
	/// <param name="rp">
	/// the process handling the current receive. Hooks may obtain
	///            details about the destination repository through this handle.
	/// </param>
	/// <param name="commands">
	/// unmodifiable set of successfully completed commands. May be
	///            the empty set.
	/// </param>
	void OnPostReceive(ReceivePack rp, Collection<ReceiveCommand> commands);
}

public sealed class PostReceiveHookLambda(System.Action<ReceivePack, Collection<ReceiveCommand>> body) : IPostReceiveHook {
	public void OnPostReceive(ReceivePack a0, Collection<ReceiveCommand> a1) {
		body(a0, a1);
	}
}
