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

/*
 * Exception handler for processing {@link ReceiveCommand}.
 *
 * @since 5.7
 */
public interface ReceiveCommandErrorHandler {
	/*
	 * Handle an exception thrown while validating the new commit ID.
	 *
	 * @param cmd
	 *            offending command
	 * @param e
	 *            exception thrown
	 */
	void HandleNewIdValidationException(ReceiveCommand cmd, System.IO.IOException e) {
		cmd.SetResult(ReceiveCommand.Result.REJECTED_MISSING_OBJECT, cmd.GetNewId().Name());
	}

	/*
	 * Handle an exception thrown while validating the old commit ID.
	 *
	 * @param cmd
	 *            offending command
	 * @param e
	 *            exception thrown
	 */
	void HandleOldIdValidationException(ReceiveCommand cmd, System.IO.IOException e) {
		cmd.SetResult(ReceiveCommand.Result.REJECTED_MISSING_OBJECT, cmd.GetOldId().Name());
	}

	/*
	 * Handle an exception thrown while checking if the update is fast-forward.
	 *
	 * @param cmd
	 *            offending command
	 * @param e
	 *            exception thrown
	 */
	void HandleFastForwardCheckException(ReceiveCommand cmd, System.IO.IOException e) {
		if (e is MissingObjectException) {
			cmd.SetResult(ReceiveCommand.Result.REJECTED_MISSING_OBJECT, e.Message);
		}
		else {
			cmd.SetResult(ReceiveCommand.Result.REJECTED_OTHER_REASON);
		}
	}

	/*
	 * Handle an exception thrown while checking if the update is fast-forward.
	 *
	 * @param cmds
	 *            commands being processed
	 * @param e
	 *            exception thrown
	 */
	void HandleBatchRefUpdateException(List<ReceiveCommand> cmds, System.IO.IOException e) {
		foreach (ReceiveCommand cmd in cmds) {
			if (cmd.GetResult() == ReceiveCommand.Result.NOT_ATTEMPTED) {
				cmd.Reject(e);
			}
		}
	}
}
