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

/// <summary>Provides some utility methods for implementing <see cref="IConnector"/>s.</summary>
public abstract class AbstractConnector : IConnector {
	// A somewhat sane lower bound for the maximum reply length
	[Sharpen.JavaName("MIN_REPLY_LENGTH")] private const int MinReplyLength = 8 * 1024;

	/// <summary>Default maximum reply length. 256kB is the OpenSSH limit.</summary>
	[Sharpen.JavaName("DEFAULT_MAX_REPLY_LENGTH")] protected internal const int DefaultMaxReplyLength = 256 * 1024;

	private readonly int maxReplyLength;

	/// <summary>Creates a new instance using the <see cref="AbstractConnector.DefaultMaxReplyLength"/>.</summary>
	protected internal AbstractConnector() : this(DefaultMaxReplyLength) {
	}

	/// <summary>Creates a new instance.</summary>
	/// <param name="maxReplyLength">maximum number of payload bytes we're ready to accept</param>
	protected internal AbstractConnector(int maxReplyLength) {
		if (maxReplyLength < MinReplyLength) {
			throw new System.ArgumentException("Maximum payload length too small");
			//$NON-NLS-1$
		}
		this.maxReplyLength = maxReplyLength;
	}

	/// <summary>
	/// Retrieves the maximum message length this <see cref="AbstractConnector"/> is
	/// configured for.
	/// </summary>
	/// <value>the maximum message length</value>
	protected internal virtual int MaximumMessageLength => this.maxReplyLength;

	/// <summary>
	/// Prepares a message for sending by inserting the command and message
	/// length.
	/// </summary>
	/// <param name="command">SSH agent command the request is for</param>
	/// <param name="message">about to be sent, including the 5 spare bytes at the front</param>
	/// <exception cref="System.ArgumentException">if <c>message</c> has less than 5 bytes</exception>
	protected internal virtual void PrepareMessage(byte command, byte[] message) {
		Objects.RequireNonNull<byte[]>(message);
		if (message.Length < 5) {
			// No translation; internal error
			throw new System.ArgumentException("Message buffer for " + SshAgentConstants.GetCommandMessageName((sbyte)command) + " must have at least 5 bytes; have only " + message.Length);
		}
		BufferUtils.PutUInt(message.Length - 4, message);
		message[4] = command;
	}

	/// <summary>Checks the received length of a reply.</summary>
	/// <param name="command">SSH agent command the reply is for</param>
	/// <param name="length">length as received: number of payload bytes</param>
	/// <returns>the length as an <c>int</c></returns>
	/// <exception cref="System.IO.IOException">if the length is invalid</exception>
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
