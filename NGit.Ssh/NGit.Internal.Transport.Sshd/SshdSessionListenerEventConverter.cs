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

/*
 * Converts Apache MINA sshd
 * {@link org.apache.sshd.common.session.SessionListener.Event} values into
 * JGit's {@link org.eclipse.jgit.transport.sshd.SshdSessionListener.Event}
 * without exposing Apache MINA sshd types.
 */
internal sealed class SshdSessionListenerEventConverter {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(SshdSessionListenerEventConverter));

	private SshdSessionListenerEventConverter() {
		// No instantiation
	}

	internal static SshdSessionListener.Event FromApache(SessionListener.Event @event) {
		switch (@event?.Ordinal()) {
		case 0 /* KeyEstablished */:
			return SshdSessionListener.Event.KEY_ESTABLISHED;
		case 1 /* Authenticated */:
			return SshdSessionListener.Event.AUTHENTICATED;
		case 2 /* KexCompleted */:
			return SshdSessionListener.Event.KEX_COMPLETED;
		case null:
			return null;
		default:
			{
				LOG.Warn("Unrecognized Apache SSHD session event: {}", @event);
				//$NON-NLS-1$
				return null;
			}
		}
	}
}
