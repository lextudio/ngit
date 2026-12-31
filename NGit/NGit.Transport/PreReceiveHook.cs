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
/// Hook invoked by <see cref="ReceivePack"/> before any
/// updates are executed.
/// </summary>
/// <remarks>
/// <para>
/// The hook is called with any commands that are deemed valid after parsing them
/// from the client and applying the standard receive configuration options to
/// them:
/// </para><list type="bullet">
/// <item><description><c>receive.denyDenyDeletes</c></description></item>
/// <item><description><c>receive.denyNonFastForwards</c></description></item>
/// </list>
/// This means the hook will not receive a non-fast-forward update command if
/// denyNonFastForwards is set to true in the configuration file. To get all
/// commands within the hook, see
/// <see cref="ReceivePack.AllCommands"/>.
/// <para>
/// As the hook is invoked prior to the commands being executed, the hook may
/// choose to block any command by setting its result status with
/// <see cref="ReceiveCommand.SetResult"/>.
/// </para><para>
/// The hook may also choose to perform the command itself (or merely pretend
/// that it has performed the command), by setting the result status to
/// <see cref="ReceiveCommand.Result.Ok"/>.
/// </para><para>
/// Hooks should run quickly, as they block the caller thread and the client
/// process from completing.
/// </para><para>
/// Hooks may send optional messages back to the client via methods on
/// <see cref="ReceivePack"/>. Implementors should be aware
/// that not all network transports support this output, so some (or all)
/// messages may simply be discarded. These messages should be advisory only.</para>
/// </remarks>
[Sharpen.JavaName("PreReceiveHook")]
public interface IPreReceiveHook {
	/// <summary>A simple no-op hook.</summary>
	[Sharpen.JavaName("NULL")] public static readonly IPreReceiveHook Null = new PreReceiveHookLambda((rp, commands) => {
		// Do nothing.
	});

	/// <summary>Invoked just before commands are executed.</summary>
	/// <param name="rp">
	/// the process handling the current receive. Hooks may obtain
	///            details about the destination repository through this handle.
	/// </param>
	/// <param name="commands">
	/// unmodifiable set of valid commands still pending execution.
	///            May be the empty set.
	/// </param>
	/// <remarks>See the class description for how this method can impact execution.</remarks>
	void OnPreReceive(ReceivePack rp, Collection<ReceiveCommand> commands);
}

public sealed class PreReceiveHookLambda(System.Action<ReceivePack, Collection<ReceiveCommand>> body) : IPreReceiveHook {
	public void OnPreReceive(ReceivePack a0, Collection<ReceiveCommand> a1) {
		body(a0, a1);
	}
}
