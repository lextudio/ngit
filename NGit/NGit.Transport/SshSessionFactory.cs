/*
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, 2022 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using SystemReader = NGit.Util.SystemReader;
using TransportException = NGit.Errors.TransportException;

/// <summary>Creates and destroys SSH connections to a remote system.</summary>
/// <remarks>
/// <para>
/// Different implementations of the session factory may be used to control
/// communicating with the end-user as well as reading their personal SSH
/// configuration settings, such as known hosts and private keys.
/// </para>
/// <para>
/// A <see cref="RemoteSession"/> must be returned to the factory that created it.
/// Callers are encouraged to retain the SshSessionFactory for the duration of
/// the period they are using the session.
/// </para>
/// </remarks>
public abstract class SshSessionFactory {
	internal class DefaultFactory {
		internal static volatile SshSessionFactory INSTANCE = LoadSshSessionFactory();

		internal static SshSessionFactory LoadSshSessionFactory() {
			ServiceLoader<SshSessionFactory> loader = ServiceLoader.Load<SshSessionFactory>(typeof(SshSessionFactory));
			Iterator<SshSessionFactory> iter = loader.Iterator();
			if (iter.HasNext()) {
				return iter.Next();
			}
			return null;
		}

		internal DefaultFactory() {
			// No instantiation
		}

		public static SshSessionFactory GetInstance() {
			return INSTANCE;
		}

		public static void SetInstance(SshSessionFactory newFactory) {
			if (newFactory != null) {
				INSTANCE = newFactory;
			}
			else {
				INSTANCE = LoadSshSessionFactory();
			}
		}
	}

	/// <summary>Gets the currently configured JVM-wide factory.</summary>
	/// <returns>factory the current factory for this JVM.</returns>
	/// <remarks>
	/// By default the factory will read from the user's <c>$HOME/.ssh</c> and
	/// assume OpenSSH compatibility.
	/// </remarks>
	public static SshSessionFactory GetInstance() {
		return SshSessionFactory.DefaultFactory.GetInstance();
	}

	/// <summary>Changes the JVM-wide factory to a different implementation.</summary>
	/// <param name="newFactory">
	/// factory for future sessions to be created through; if
	///            <c>null</c> the default factory will be restored.
	/// </param>
	public static void SetInstance(SshSessionFactory newFactory) {
		SshSessionFactory.DefaultFactory.SetInstance(newFactory);
	}

	/// <summary>
	/// Retrieves the local user name as defined by the system property
	/// "user.name".
	/// </summary>
	/// <returns>the user name</returns>
	public static string GetLocalUserName() {
		return SystemReader.GetInstance().GetProperty(Constants.OS_USER_NAME_KEY);
	}

	/// <summary>
	/// Opens (or reuses) a session to a host. The returned session is connected
	/// and authenticated and is ready for further use.
	/// </summary>
	/// <param name="uri">URI of the remote host to connect to</param>
	/// <param name="credentialsProvider">
	/// provider to support authentication, may be <c>null</c> if no
	///            user input for authentication is needed
	/// </param>
	/// <param name="fs">
	/// the file system abstraction to use for certain file
	///            operations, such as reading configuration files
	/// </param>
	/// <param name="tms">connection timeout for creating the session, in milliseconds</param>
	/// <returns>
	/// a connected and authenticated session for communicating with the
	///         remote host given by the <c>uri</c>
	/// </returns>
	/// <exception cref="TransportException">if the session could not be created</exception>
	public abstract RemoteSession GetSession(URIish uri, CredentialsProvider credentialsProvider, FS fs, int tms);

	/// <summary>The name of the type of session factory.</summary>
	/// <value>the name of the type of session factory.</value>
	public abstract string Type { get; }

	/// <summary>Closes (or recycles) a session to a host.</summary>
	/// <param name="session">
	/// a session previously obtained from this factory's
	///            <see cref="SshSessionFactory.GetSession"/>
	///            method.
	/// </param>
	public virtual void ReleaseSession(RemoteSession session) {
		session.Disconnect();
	}
}
