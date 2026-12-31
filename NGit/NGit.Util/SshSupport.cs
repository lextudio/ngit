/*
 * Copyright (C) 2018, Markus Duft <markus.duft@ssi-schaefer.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using CommandFailedException = NGit.Errors.CommandFailedException;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using IRemoteSession = NGit.Transport.IRemoteSession;
using JGitText = NGit.Internal.JGitText;
using MessageWriter = NGit.Util.Io.MessageWriter;
using SshSessionFactory = NGit.Transport.SshSessionFactory;
using StreamCopyThread = NGit.Util.Io.StreamCopyThread;
using URIish = NGit.Transport.URIish;

/// <summary>Extra utilities to support usage of SSH.</summary>
public class SshSupport {
	/// <summary>
	/// Utility to execute a remote SSH command and read the first line of
	/// output.
	/// </summary>
	/// <param name="sshUri">the SSH remote URI</param>
	/// <param name="provider">the <see cref="CredentialsProvider"/> or <c>null</c>.</param>
	/// <param name="fs">
	/// the <see cref="FS"/> implementation passed to
	///            <see cref="SshSessionFactory"/>
	/// </param>
	/// <param name="command">the remote command to execute.</param>
	/// <param name="timeout">
	/// a timeout in seconds. The timeout may be exceeded in corner
	///            cases.
	/// </param>
	/// <returns>The entire output read from stdout.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="CommandFailedException">
	/// if the ssh command execution failed, error message contains
	///             the content of stderr.
	/// </exception>
	public static string RunSshCommand(URIish sshUri, CredentialsProvider provider, FS fs, string command, int timeout) {
		IRemoteSession session = null;
		Process process = null;
		StreamCopyThread errorThread = null;
		StreamCopyThread outThread = null;
		CommandFailedException failure = null;
		MessageWriter stderr = new MessageWriter();
		MessageWriter stdout = new MessageWriter();
		string @out;
		try {
			long start = JavaSystem.NanoTime();
			session = SshSessionFactory.GetInstance().GetSession(sshUri, provider, fs, 1000 * timeout);
			int commandTimeout = timeout;
			if (timeout > 0) {
				commandTimeout = CheckTimeout(command, timeout, start);
			}
			process = session.Exec(command, commandTimeout);
			if (timeout > 0) {
				commandTimeout = CheckTimeout(command, timeout, start);
			}
			errorThread = new StreamCopyThread(process.GetErrorStream(), stderr.RawStream);
			errorThread.Start();
			outThread = new StreamCopyThread(process.GetInputStream(), stdout.RawStream);
			outThread.Start();
			try {
				bool finished = false;
				if (timeout <= 0) {
					process.WaitFor();
					finished = true;
				}
				else {
					finished = process.WaitFor(commandTimeout, TimeUnit.SECONDS);
				}
				if (finished) {
					@out = stdout.ToString();
				}
				else {
					@out = null;
					// still running after timeout
				}
			}
			catch (System.Threading.ThreadInterruptedException e) {
				@out = null;
				// error
			}
		}
		finally {
			if (errorThread != null) {
				try {
					errorThread.Halt();
				}
				catch (System.Threading.ThreadInterruptedException e) {
					// Stop waiting and return anyway.
				}
				finally {
					errorThread = null;
				}
			}
			if (outThread != null) {
				try {
					outThread.Halt();
				}
				catch (System.Threading.ThreadInterruptedException e) {
					// Stop waiting and return anyway.
				}
				finally {
					outThread = null;
				}
			}
			if (process != null) {
				try {
					if (process.ExitValue() != 0) {
						failure = new CommandFailedException(process.ExitValue(), MessageFormat.Format(JGitText.Get().sshCommandFailed, command, stderr.ToString()));
					}
					// It was successful after all
					@out = stdout.ToString();
				}
				catch (IllegalThreadStateException e) {
					failure = new CommandFailedException(0, MessageFormat.Format(JGitText.Get().sshCommandTimeout, command, Integer.ValueOf(timeout)));
				}
				process.Destroy();
			}
			stderr.Close();
			stdout.Close();
			if (session != null) {
				SshSessionFactory.GetInstance().ReleaseSession(session);
			}
		}
		if (failure != null) {
			throw failure;
		}
		return @out;
	}

	private static int CheckTimeout(string command, int timeout, long since) {
		long elapsed = JavaSystem.NanoTime() - since;
		int newTimeout = timeout - (int)TimeUnit.NANOSECONDS.ToSeconds(elapsed);
		if (newTimeout <= 0) {
			// All time used up for connecting the session
			throw new CommandFailedException(0, MessageFormat.Format(JGitText.Get().sshCommandTimeout, command, Integer.ValueOf(timeout)));
		}
		return newTimeout;
	}
}
