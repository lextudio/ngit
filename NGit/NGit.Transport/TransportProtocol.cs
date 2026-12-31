/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using NotSupportedException = NGit.Errors.NotSupportedException;
using Repository = NGit.Repository;
using TransportException = NGit.Errors.TransportException;

/// <summary>Describes a way to connect to another Git repository.</summary>
/// <remarks>
/// <para>
/// Implementations of this class are typically immutable singletons held by
/// static class members, for example:
///
/// <code>
/// package com.example.my_transport;
///
/// class MyTransport extends Transport {
/// 	public static final TransportProtocol PROTO = new TransportProtocol() {
/// 		public String getName() {
/// 			return &quot;My Protocol&quot;;
/// 		}
/// 	};
/// }
/// </code>
///
/// </para><para>
/// Applications may register additional protocols for use by JGit by calling
/// <see cref="Transport.Register"/>.
/// Because that API holds onto the protocol object by a WeakReference,
/// applications must ensure their own ClassLoader retains the TransportProtocol
/// for the life of the application. Using a static singleton pattern as above
/// will ensure the protocol is valid so long as the ClassLoader that defines it
/// remains valid.
/// </para><para>
/// Applications may automatically register additional protocols by filling in
/// the names of their TransportProtocol defining classes using the services file
/// <c>META-INF/services/org.eclipse.jgit.transport.Transport</c>. For each
/// class name listed in the services file, any static fields of type
/// <c>TransportProtocol</c> will be automatically registered. For the above
/// example the string <c>com.example.my_transport.MyTransport</c> should be
/// listed in the file, as that is the name of the class that defines the static
/// PROTO singleton.</para>
/// </remarks>
public abstract class TransportProtocol {
	/// <summary>Fields within a <see cref="URIish"/> that a transport uses.</summary>
	public class URIishField : Sharpen.Enum {
		/// <summary>the user field</summary>
		[Sharpen.JavaName("USER")] public static readonly URIishField User = (URIishField)new URIishField().Init("USER", 0);

		/// <summary>the pass (aka password) field</summary>
		[Sharpen.JavaName("PASS")] public static readonly URIishField Pass = (URIishField)new URIishField().Init("PASS", 1);

		/// <summary>the host field</summary>
		[Sharpen.JavaName("HOST")] public static readonly URIishField Host = (URIishField)new URIishField().Init("HOST", 2);

		/// <summary>the port field</summary>
		[Sharpen.JavaName("PORT")] public static readonly URIishField Port = (URIishField)new URIishField().Init("PORT", 3);

		/// <summary>the path field</summary>
		[Sharpen.JavaName("PATH")] public static readonly URIishField Path = (URIishField)new URIishField().Init("PATH", 4);

		private static readonly URIishField[] values_ = { User, Pass, Host, Port, Path };

		public static URIishField[] Values() {
			return (URIishField[])values_.Clone();
		}

		public static URIishField ValueOf(string name) {
			return (URIishField)Sharpen.Enum.ValueOf(typeof(URIishField), name);
		}
	}

	/// <summary>Get text name of the protocol suitable for display to a user.</summary>
	/// <value>text name of the protocol suitable for display to a user.</value>
	public abstract string Name { get; }

	/// <summary>Get immutable set of schemes supported by this protocol.</summary>
	/// <value>immutable set of schemes supported by this protocol.</value>
	public virtual Set<string> Schemes => Collections.EmptySet<string>();

	/// <summary>Get immutable set of URIishFields that must be filled in.</summary>
	/// <value>immutable set of URIishFields that must be filled in.</value>
	public virtual Set<TransportProtocol.URIishField> RequiredFields => Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.Path));

	/// <summary>Get immutable set of URIishFields that may be filled in.</summary>
	/// <value>immutable set of URIishFields that may be filled in.</value>
	public virtual Set<TransportProtocol.URIishField> OptionalFields => Collections.EmptySet<TransportProtocol.URIishField>();

	/// <summary>Get the default port if the protocol supports a port, else -1.</summary>
	/// <value>the default port if the protocol supports a port, else -1.</value>
	public virtual int DefaultPort => -1;

	/// <summary>Determine if this protocol can handle a particular URI.</summary>
	/// <param name="uri">address of the Git repository; never null.</param>
	/// <returns>true if this protocol can handle this URI; false otherwise.</returns>
	/// <remarks>
	/// <para>
	/// Implementations should try to avoid looking at the local filesystem, but
	/// may look at implementation specific configuration options in the remote
	/// block of <c>local.getConfig()</c> using <c>remoteName</c> if the name
	/// is non-null.
	/// </para><para>
	/// The default implementation of this method matches the scheme against
	/// <see cref="TransportProtocol.Schemes"/>, required fields against
	/// <see cref="TransportProtocol.RequiredFields"/>, and optional fields against
	/// <see cref="TransportProtocol.OptionalFields"/>, returning true only if all of the fields
	/// match the specification.</para>
	/// </remarks>
	public virtual bool CanHandle(URIish uri) {
		return CanHandle(uri, null, null);
	}

	/// <summary>Determine if this protocol can handle a particular URI.</summary>
	/// <param name="uri">address of the Git repository; never null.</param>
	/// <param name="local">
	/// the local repository that will communicate with the other Git
	///            repository. May be null if the caller is only asking about a
	///            specific URI and does not have a local Repository.
	/// </param>
	/// <param name="remoteName">
	/// name of the remote, if the remote as configured in
	///            <c>local</c>; otherwise null.
	/// </param>
	/// <returns>true if this protocol can handle this URI; false otherwise.</returns>
	/// <remarks>
	/// <para>
	/// Implementations should try to avoid looking at the local filesystem, but
	/// may look at implementation specific configuration options in the remote
	/// block of <c>local.getConfig()</c> using <c>remoteName</c> if the name
	/// is non-null.
	/// </para><para>
	/// The default implementation of this method matches the scheme against
	/// <see cref="TransportProtocol.Schemes"/>, required fields against
	/// <see cref="TransportProtocol.RequiredFields"/>, and optional fields against
	/// <see cref="TransportProtocol.OptionalFields"/>, returning true only if all of the fields
	/// match the specification.</para>
	/// </remarks>
	public virtual bool CanHandle(URIish uri, Repository local, string remoteName) {
		if (!Schemes.IsEmpty() && !Schemes.Contains(uri.Scheme)) {
			return false;
		}
		foreach (TransportProtocol.URIishField field in RequiredFields) {
			switch (field.Ordinal()) {
			case 0 /* USER */:
				if (uri.User == null || uri.User.Length == 0) {
					return false;
				}
				break;
			case 1 /* PASS */:
				if (uri.Pass == null || uri.Pass.Length == 0) {
					return false;
				}
				break;
			case 2 /* HOST */:
				if (uri.Host == null || uri.Host.Length == 0) {
					return false;
				}
				break;
			case 3 /* PORT */:
				if (uri.Port <= 0) {
					return false;
				}
				break;
			case 4 /* PATH */:
				if (uri.Path == null || uri.Path.Length == 0) {
					return false;
				}
				break;
			default:
				return false;
			}
		}
		Set<TransportProtocol.URIishField> canHave = EnumSet.CopyOf<TransportProtocol.URIishField>(RequiredFields);
		canHave.AddAll(OptionalFields);
		if (uri.User != null && !canHave.Contains(TransportProtocol.URIishField.User)) {
			return false;
		}
		if (uri.Pass != null && !canHave.Contains(TransportProtocol.URIishField.Pass)) {
			return false;
		}
		if (uri.Host != null && !canHave.Contains(TransportProtocol.URIishField.Host)) {
			return false;
		}
		if (uri.Port > 0 && !canHave.Contains(TransportProtocol.URIishField.Port)) {
			return false;
		}
		if (uri.Path != null && !canHave.Contains(TransportProtocol.URIishField.Path)) {
			return false;
		}
		return true;
	}

	/// <summary>Open a Transport instance to the other repository.</summary>
	/// <param name="uri">address of the Git repository.</param>
	/// <param name="local">
	/// the local repository that will communicate with the other Git
	///            repository.
	/// </param>
	/// <param name="remoteName">
	/// name of the remote, if the remote as configured in
	///            <c>local</c>; otherwise null.
	/// </param>
	/// <returns>the transport.</returns>
	/// <exception cref="NotSupportedException">this protocol does not support the URI.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	/// <remarks>
	/// <para>
	/// Implementations should avoid making remote connections until an operation
	/// on the returned Transport is invoked, however they may fail fast here if
	/// they know a connection is impossible, such as when using the local
	/// filesystem and the target path does not exist.
	/// </para><para>
	/// Implementations may access implementation-specific configuration options
	/// within <c>local.getConfig()</c> using the remote block named by the
	/// <c>remoteName</c>, if the name is non-null.</para>
	/// </remarks>
	public abstract Transport Open(URIish uri, Repository local, string remoteName);

	/// <summary>
	/// Open a new transport instance to the remote repository. Use default
	/// configuration instead of reading from configuration files.
	/// </summary>
	/// <param name="uri">a <see cref="URIish"/> object.</param>
	/// <returns>new Transport</returns>
	/// <exception cref="NotSupportedException">this protocol does not support the URI.</exception>
	/// <exception cref="TransportException">the transport cannot open this URI.</exception>
	public virtual Transport Open(URIish uri) {
		throw new NotSupportedException(JGitText.Get().transportNeedsRepository);
	}
}
