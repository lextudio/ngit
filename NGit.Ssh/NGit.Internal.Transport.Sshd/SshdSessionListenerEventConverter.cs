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
using SessionListener = SshdSharp.Common.Session.SessionListener;
using SshdSessionListener = NGit.Transport.Sshd.SshdSessionListener;

/// <summary>
/// Converts Apache MINA sshd
/// <see cref="SessionListener.Event"/> values into
/// JGit's <see cref="SshdSessionListener.Event"/>
/// without exposing Apache MINA sshd types.
/// </summary>
internal sealed class SshdSessionListenerEventConverter {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SshdSessionListenerEventConverter));

	private SshdSessionListenerEventConverter() {
		// No instantiation
	}

	internal static SshdSessionListener.Event FromApache(SessionListener.Event @event) {
		switch (@event?.Ordinal()) {
		case 0 /* KeyEstablished */:
			return SshdSessionListener.Event.KeyEstablished;
		case 1 /* Authenticated */:
			return SshdSessionListener.Event.Authenticated;
		case 2 /* KexCompleted */:
			return SshdSessionListener.Event.KexCompleted;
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
