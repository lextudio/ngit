/*
 * Copyright (C) 2026 Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using ISessionListener = SshdSharp.Common.Session.ISessionListener;
using ISshdSessionListener = NGit.Transport.Sshd.ISshdSessionListener;

/// <summary>
/// Converts Apache MINA sshd
/// <see cref="ISessionListener.Event"/> values into
/// JGit's <see cref="ISshdSessionListener.Event"/>
/// without exposing Apache MINA sshd types.
/// </summary>
internal sealed class SshdSessionListenerEventConverter {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SshdSessionListenerEventConverter));

	private SshdSessionListenerEventConverter() {
		// No instantiation
	}

	internal static ISshdSessionListener.Event FromApache(ISessionListener.Event @event) {
		switch (@event?.Ordinal()) {
		case 0 /* KeyEstablished */:
			return ISshdSessionListener.Event.KeyEstablished;
		case 1 /* Authenticated */:
			return ISshdSessionListener.Event.Authenticated;
		case 2 /* KexCompleted */:
			return ISshdSessionListener.Event.KexCompleted;
		case null:
			return null;
		default:
			{
				Log.Warn("Unrecognized Apache SSHD session event: {}", @event);
				//$NON-NLS-1$
				return null;
			}
		}
	}
}
