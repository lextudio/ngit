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

/*
 * Describes a way to connect to another Git repository.
 * <p>
 * Implementations of this class are typically immutable singletons held by
 * static class members, for example:
 *
 * <pre>
 * package com.example.my_transport;
 *
 * class MyTransport extends Transport {
 * 	public static final TransportProtocol PROTO = new TransportProtocol() {
 * 		public String getName() {
 * 			return &quot;My Protocol&quot;;
 * 		}
 * 	};
 * }
 * </pre>
 *
 * <p>
 * Applications may register additional protocols for use by JGit by calling
 * {@link org.eclipse.jgit.transport.Transport#register(TransportProtocol)}.
 * Because that API holds onto the protocol object by a WeakReference,
 * applications must ensure their own ClassLoader retains the TransportProtocol
 * for the life of the application. Using a static singleton pattern as above
 * will ensure the protocol is valid so long as the ClassLoader that defines it
 * remains valid.
 * <p>
 * Applications may automatically register additional protocols by filling in
 * the names of their TransportProtocol defining classes using the services file
 * {@code META-INF/services/org.eclipse.jgit.transport.Transport}. For each
 * class name listed in the services file, any static fields of type
 * {@code TransportProtocol} will be automatically registered. For the above
 * example the string {@code com.example.my_transport.MyTransport} should be
 * listed in the file, as that is the name of the class that defines the static
 * PROTO singleton.
 */
public abstract class TransportProtocol {
	/* Fields within a {@link URIish} that a transport uses. */
	public class URIishField : Sharpen.Enum {
		/* the user field */
		public static readonly URIishField USER = (URIishField)new URIishField().Init("USER", 0);

		/* the pass (aka password) field */
		public static readonly URIishField PASS = (URIishField)new URIishField().Init("PASS", 1);

		/* the host field */
		public static readonly URIishField HOST = (URIishField)new URIishField().Init("HOST", 2);

		/* the port field */
		public static readonly URIishField PORT = (URIishField)new URIishField().Init("PORT", 3);

		/* the path field */
		public static readonly URIishField PATH = (URIishField)new URIishField().Init("PATH", 4);

		private static readonly URIishField[] values_ = { USER, PASS, HOST, PORT, PATH };

		public static URIishField[] Values() {
			return (URIishField[])values_.Clone();
		}

		public static URIishField ValueOf(string name) {
			return (URIishField)Sharpen.Enum.ValueOf(typeof(URIishField), name);
		}
	}

	/*
	 * Get text name of the protocol suitable for display to a user.
	 *
	 * @return text name of the protocol suitable for display to a user.
	 */
	public abstract string GetName();

	/*
	 * Get immutable set of schemes supported by this protocol.
	 *
	 * @return immutable set of schemes supported by this protocol.
	 */
	public virtual Set<string> GetSchemes() {
		return Collections.EmptySet<string>();
	}

	/*
	 * Get immutable set of URIishFields that must be filled in.
	 *
	 * @return immutable set of URIishFields that must be filled in.
	 */
	public virtual Set<TransportProtocol.URIishField> GetRequiredFields() {
		return Collections.UnmodifiableSet<TransportProtocol.URIishField>(EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.PATH));
	}

	/*
	 * Get immutable set of URIishFields that may be filled in.
	 *
	 * @return immutable set of URIishFields that may be filled in.
	 */
	public virtual Set<TransportProtocol.URIishField> GetOptionalFields() {
		return Collections.EmptySet<TransportProtocol.URIishField>();
	}

	/*
	 * Get the default port if the protocol supports a port, else -1.
	 *
	 * @return the default port if the protocol supports a port, else -1.
	 */
	public virtual int GetDefaultPort() {
		return -1;
	}

	/*
	 * Determine if this protocol can handle a particular URI.
	 * <p>
	 * Implementations should try to avoid looking at the local filesystem, but
	 * may look at implementation specific configuration options in the remote
	 * block of {@code local.getConfig()} using {@code remoteName} if the name
	 * is non-null.
	 * <p>
	 * The default implementation of this method matches the scheme against
	 * {@link #getSchemes()}, required fields against
	 * {@link #getRequiredFields()}, and optional fields against
	 * {@link #getOptionalFields()}, returning true only if all of the fields
	 * match the specification.
	 *
	 * @param uri
	 *            address of the Git repository; never null.
	 * @return true if this protocol can handle this URI; false otherwise.
	 */
	public virtual bool CanHandle(URIish uri) {
		return CanHandle(uri, null, null);
	}

	/*
	 * Determine if this protocol can handle a particular URI.
	 * <p>
	 * Implementations should try to avoid looking at the local filesystem, but
	 * may look at implementation specific configuration options in the remote
	 * block of {@code local.getConfig()} using {@code remoteName} if the name
	 * is non-null.
	 * <p>
	 * The default implementation of this method matches the scheme against
	 * {@link #getSchemes()}, required fields against
	 * {@link #getRequiredFields()}, and optional fields against
	 * {@link #getOptionalFields()}, returning true only if all of the fields
	 * match the specification.
	 *
	 * @param uri
	 *            address of the Git repository; never null.
	 * @param local
	 *            the local repository that will communicate with the other Git
	 *            repository. May be null if the caller is only asking about a
	 *            specific URI and does not have a local Repository.
	 * @param remoteName
	 *            name of the remote, if the remote as configured in
	 *            {@code local}; otherwise null.
	 * @return true if this protocol can handle this URI; false otherwise.
	 */
	public virtual bool CanHandle(URIish uri, Repository local, string remoteName) {
		if (!GetSchemes().IsEmpty() && !GetSchemes().Contains(uri.GetScheme())) {
			return false;
		}
		foreach (TransportProtocol.URIishField field in GetRequiredFields()) {
			switch (field.Ordinal()) {
			case 0 /* USER */:
				if (uri.GetUser() == null || uri.GetUser().Length == 0) {
					return false;
				}
				break;
			case 1 /* PASS */:
				if (uri.GetPass() == null || uri.GetPass().Length == 0) {
					return false;
				}
				break;
			case 2 /* HOST */:
				if (uri.GetHost() == null || uri.GetHost().Length == 0) {
					return false;
				}
				break;
			case 3 /* PORT */:
				if (uri.GetPort() <= 0) {
					return false;
				}
				break;
			case 4 /* PATH */:
				if (uri.GetPath() == null || uri.GetPath().Length == 0) {
					return false;
				}
				break;
			default:
				return false;
			}
		}
		Set<TransportProtocol.URIishField> canHave = EnumSet.CopyOf<TransportProtocol.URIishField>(GetRequiredFields());
		canHave.AddAll(GetOptionalFields());
		if (uri.GetUser() != null && !canHave.Contains(TransportProtocol.URIishField.USER)) {
			return false;
		}
		if (uri.GetPass() != null && !canHave.Contains(TransportProtocol.URIishField.PASS)) {
			return false;
		}
		if (uri.GetHost() != null && !canHave.Contains(TransportProtocol.URIishField.HOST)) {
			return false;
		}
		if (uri.GetPort() > 0 && !canHave.Contains(TransportProtocol.URIishField.PORT)) {
			return false;
		}
		if (uri.GetPath() != null && !canHave.Contains(TransportProtocol.URIishField.PATH)) {
			return false;
		}
		return true;
	}

	/*
	 * Open a Transport instance to the other repository.
	 * <p>
	 * Implementations should avoid making remote connections until an operation
	 * on the returned Transport is invoked, however they may fail fast here if
	 * they know a connection is impossible, such as when using the local
	 * filesystem and the target path does not exist.
	 * <p>
	 * Implementations may access implementation-specific configuration options
	 * within {@code local.getConfig()} using the remote block named by the
	 * {@code remoteName}, if the name is non-null.
	 *
	 * @param uri
	 *            address of the Git repository.
	 * @param local
	 *            the local repository that will communicate with the other Git
	 *            repository.
	 * @param remoteName
	 *            name of the remote, if the remote as configured in
	 *            {@code local}; otherwise null.
	 * @return the transport.
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             this protocol does not support the URI.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
	public abstract Transport Open(URIish uri, Repository local, string remoteName);

	/*
	 * Open a new transport instance to the remote repository. Use default
	 * configuration instead of reading from configuration files.
	 *
	 * @param uri
	 *            a {@link org.eclipse.jgit.transport.URIish} object.
	 * @return new Transport
	 * @throws org.eclipse.jgit.errors.NotSupportedException
	 *             this protocol does not support the URI.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             the transport cannot open this URI.
	 */
	public virtual Transport Open(URIish uri) {
		throw new NotSupportedException(JGitText.Get().transportNeedsRepository);
	}
}
