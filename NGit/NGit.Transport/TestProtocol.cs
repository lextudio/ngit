/*
 * Copyright (C) 2015, Google Inc. and others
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

/// <summary>Protocol for transport between manually-specified repositories in tests.</summary>
/// <typeparam name="C">the connection type</typeparam>
/// <remarks>
/// <para>
/// Remote repositories are registered using
/// <see cref="TestProtocol{C}.Register"/>, after which they can be accessed using
/// the returned URI. As this class provides both the client side (the protocol)
/// and the server side, the caller is responsible for setting up and passing the
/// connection context, whatever form that may take.
/// </para><para>
/// Unlike the other built-in protocols, which are automatically-registered
/// singletons, callers are expected to register/unregister specific protocol
/// instances on demand with
/// <see cref="Transport.Register"/>.</para>
/// </remarks>
public class TestProtocol<C> : TransportProtocol {
	internal class Handle {
		internal readonly C req;

		internal readonly Repository remote;

		internal Handle(TestProtocol<C> outer_, C req, Repository remote) {
			this.outer_ = outer_;
			this.req = req;
			this.remote = remote;
		}

		internal readonly TestProtocol<C> outer_;
	}

	internal readonly global::NGit.Transport.Resolver.IUploadPackFactory<C> uploadPackFactory;

	internal readonly global::NGit.Transport.Resolver.IReceivePackFactory<C> receivePackFactory;

	internal readonly HashMap<URIish, TestProtocol<C>.Handle> handles;

	/// <summary>Constructor for TestProtocol.</summary>
	/// <param name="uploadPackFactory">
	/// factory for creating
	///            <see cref="UploadPack"/> used by all
	///            connections from this protocol instance.
	/// </param>
	/// <param name="receivePackFactory">
	/// factory for creating
	///            <see cref="ReceivePack"/> used by all
	///            connections from this protocol instance.
	/// </param>
	public TestProtocol(global::NGit.Transport.Resolver.IUploadPackFactory<C> uploadPackFactory, global::NGit.Transport.Resolver.IReceivePackFactory<C> receivePackFactory) {
		this.uploadPackFactory = uploadPackFactory;
		this.receivePackFactory = receivePackFactory;
		this.handles = new HashMap<URIish, TestProtocol<C>.Handle>();
	}

	public override string Name => JGitText.Get().transportProtoTest;

	public override Set<string> Schemes => Collections.Singleton<string>(TestProtocol.Scheme);

	public override Transport Open(URIish uri, Repository local, string remoteName) {
		TestProtocol<C>.Handle h = handles.Get(uri);
		if (h == null) {
			throw new NotSupportedException(MessageFormat.Format(JGitText.Get().URINotSupported, uri));
		}
		return new TestProtocol<C>.TransportInternal(this, local, uri, h);
	}

	public override Set<TransportProtocol.URIishField> RequiredFields => EnumSet.Of<TransportProtocol.URIishField>(TransportProtocol.URIishField.Host, TransportProtocol.URIishField.Path);

	public override Set<TransportProtocol.URIishField> OptionalFields => Collections.EmptySet<TransportProtocol.URIishField>();

	/// <summary>Register a repository connection over the internal test protocol.</summary>
	/// <param name="req">
	/// connection context. This instance is reused for all connections
	///            made using this protocol; if it is stateful and usable only for
	///            one connection, the same repository should be registered
	///            multiple times.
	/// </param>
	/// <param name="remote">remote repository to connect to.</param>
	/// <returns>
	/// a URI that can be used to connect to this repository for both fetch
	///         and push.
	/// </returns>
	public virtual URIish Register(C req, Repository remote) {
		lock (this) {
			URIish uri;
			try {
				int n = handles.Size();
				uri = new URIish(TestProtocol.Scheme + "://test/conn" + n);
				//$NON-NLS-1$
			}
			catch (URISyntaxException e) {
				throw new System.InvalidOperationException(Throwables.TextOf(e), e);
			}
			handles.Put(uri, new TestProtocol<C>.Handle(this, req, remote));
			return uri;
		}
	}

	internal class TransportInternal : Transport, IPackTransport {
		internal readonly TestProtocol<C>.Handle handle;

		internal TransportInternal(TestProtocol<C> outer_, Repository local, URIish uri, TestProtocol<C>.Handle handle) : base(local, uri) {
			this.outer_ = outer_;
			this.handle = handle;
		}

		internal sealed class InternalFetchConnection_1 : InternalFetchConnection<C> {
			internal InternalFetchConnection_1(TestProtocol<C>.TransportInternal outer_, IPackTransport base0_, global::NGit.Transport.Resolver.IUploadPackFactory<C> base1_, C base2_, Repository base3_) : base(base0_, base1_, base2_, base3_) {
				this.outer_ = outer_;
			}

			internal override BasePackFetchConnection.FetchConfig GetFetchConfig() {
				return TestProtocol.fetchConfig != null ? TestProtocol.fetchConfig : base.GetFetchConfig();
			}

			internal readonly TestProtocol<C>.TransportInternal outer_;
		}

		public override IFetchConnection OpenFetch() {
			handle.remote.IncrementOpen();
			return new InternalFetchConnection_1(this, this, outer_.uploadPackFactory, handle.req, handle.remote);
		}

		public override IPushConnection OpenPush() {
			handle.remote.IncrementOpen();
			return new InternalPushConnection<C>(this, outer_.receivePackFactory, handle.req, handle.remote);
		}

		public override void Close() {
			// Resources must be established per-connection.
		}

		internal readonly TestProtocol<C> outer_;
	}
}

public static class TestProtocol {
	[Sharpen.JavaName("SCHEME")] internal const string Scheme = "test";

	//$NON-NLS-1$
	internal static BasePackFetchConnection.FetchConfig fetchConfig;

	internal static void SetFetchConfig(BasePackFetchConnection.FetchConfig c) {
		TestProtocol.fetchConfig = c;
	}
}
