/*
 * Copyright (c) 2019, Google LLC  and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using MissingObjectException = NGit.Errors.MissingObjectException;

/// <summary>Exception handler for processing <see cref="ReceiveCommand"/>.</summary>
[Sharpen.JavaName("ReceiveCommandErrorHandler")]
public interface IReceiveCommandErrorHandler {
	/// <summary>Handle an exception thrown while validating the new commit ID.</summary>
	/// <param name="cmd">offending command</param>
	/// <param name="e">exception thrown</param>
	void HandleNewIdValidationException(ReceiveCommand cmd, System.IO.IOException e) {
		cmd.SetResult(ReceiveCommand.Result.RejectedMissingObject, cmd.NewId.Name());
	}

	/// <summary>Handle an exception thrown while validating the old commit ID.</summary>
	/// <param name="cmd">offending command</param>
	/// <param name="e">exception thrown</param>
	void HandleOldIdValidationException(ReceiveCommand cmd, System.IO.IOException e) {
		cmd.SetResult(ReceiveCommand.Result.RejectedMissingObject, cmd.OldId.Name());
	}

	/// <summary>Handle an exception thrown while checking if the update is fast-forward.</summary>
	/// <param name="cmd">offending command</param>
	/// <param name="e">exception thrown</param>
	void HandleFastForwardCheckException(ReceiveCommand cmd, System.IO.IOException e) {
		if (e is MissingObjectException) {
			cmd.SetResult(ReceiveCommand.Result.RejectedMissingObject, e.Message);
		}
		else {
			cmd.SetResult(ReceiveCommand.Result.RejectedOtherReason);
		}
	}

	/// <summary>Handle an exception thrown while checking if the update is fast-forward.</summary>
	/// <param name="cmds">commands being processed</param>
	/// <param name="e">exception thrown</param>
	void HandleBatchRefUpdateException(List<ReceiveCommand> cmds, System.IO.IOException e) {
		foreach (ReceiveCommand cmd in cmds) {
			if (cmd.GetResult() == ReceiveCommand.Result.NotAttempted) {
				cmd.Reject(e);
			}
		}
	}
}
