/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd.Agent;

using Sharpen;
using BufferUtils = SshdSharp.Common.Util.Buffer.BufferUtils;
using SshAgentConstants = SshdSharp.Agent.SshAgentConstants;
using SshException = SshdSharp.Common.SshException;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;

/*
 * Provides some utility methods for implementing {@link Connector}s.
 *
 * @since 6.0
 */
public abstract class AbstractConnector : Connector {
	// A somewhat sane lower bound for the maximum reply length
	private const int MIN_REPLY_LENGTH = 8 * 1024;

	/*
	 * Default maximum reply length. 256kB is the OpenSSH limit.
	 */
	protected internal const int DEFAULT_MAX_REPLY_LENGTH = 256 * 1024;

	private readonly int maxReplyLength;

	/*
	 * Creates a new instance using the {@link #DEFAULT_MAX_REPLY_LENGTH}.
	 */
	protected internal AbstractConnector() : this(DEFAULT_MAX_REPLY_LENGTH) {
	}

	/*
	 * Creates a new instance.
	 *
	 * @param maxReplyLength
	 *            maximum number of payload bytes we're ready to accept
	 */
	protected internal AbstractConnector(int maxReplyLength) {
		if (maxReplyLength < MIN_REPLY_LENGTH) {
			throw new System.ArgumentException("Maximum payload length too small");
			//$NON-NLS-1$
		}
		this.maxReplyLength = maxReplyLength;
	}

	/*
	 * Retrieves the maximum message length this {@link AbstractConnector} is
	 * configured for.
	 *
	 * @return the maximum message length
	 */
	protected internal virtual int GetMaximumMessageLength() {
		return this.maxReplyLength;
	}

	/*
	 * Prepares a message for sending by inserting the command and message
	 * length.
	 *
	 * @param command
	 *            SSH agent command the request is for
	 * @param message
	 *            about to be sent, including the 5 spare bytes at the front
	 * @throws IllegalArgumentException
	 *             if {@code message} has less than 5 bytes
	 */
	protected internal virtual void PrepareMessage(byte command, byte[] message) {
		Objects.RequireNonNull<byte[]>(message);
		if (message.Length < 5) {
			// No translation; internal error
			throw new System.ArgumentException("Message buffer for " + SshAgentConstants.GetCommandMessageName((sbyte)command) + " must have at least 5 bytes; have only " + message.Length);
		}
		BufferUtils.PutUInt(message.Length - 4, message);
		message[4] = command;
	}

	/*
	 * Checks the received length of a reply.
	 *
	 * @param command
	 *            SSH agent command the reply is for
	 * @param length
	 *            length as received: number of payload bytes
	 * @return the length as an {@code int}
	 * @throws IOException
	 *             if the length is invalid
	 */
	protected internal virtual int ToLength(byte command, byte[] length) {
		long l = BufferUtils.GetUInt(length);
		if (l <= 0 || l > maxReplyLength - 4) {
			throw new SshException(MessageFormat.Format(SshdText.Get().sshAgentReplyLengthError, Long.ToString(l), SshAgentConstants.GetCommandMessageName((sbyte)command)));
		}
		return (int)l;
	}

	public abstract bool Connect();

	public abstract byte[] Rpc(byte a0, byte[] a1);

	public abstract void Close();
}
