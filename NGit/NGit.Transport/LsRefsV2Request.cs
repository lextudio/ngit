/*
 * Copyright (C) 2018, Google LLC. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>ls-refs protocol v2 request.</summary>
/// <remarks>This is used as an input to <see cref="IProtocolV2Hook"/>.</remarks>
public sealed class LsRefsV2Request {
	private readonly List<string> refPrefixes;

	private readonly bool symrefs;

	private readonly bool peel;

	private readonly string agent;

	private readonly string clientSID;

	private readonly List<string> serverOptions;

	private LsRefsV2Request(List<string> refPrefixes, bool symrefs, bool peel, string agent, List<string> serverOptions, string clientSID) {
		this.refPrefixes = refPrefixes;
		this.symrefs = symrefs;
		this.peel = peel;
		this.agent = agent;
		this.serverOptions = Objects.RequireNonNull<List<string>>(serverOptions);
		this.clientSID = clientSID;
	}

	/// <summary>Get ref prefixes</summary>
	/// <value>ref prefixes that the client requested.</value>
	public List<string> RefPrefixes => refPrefixes;

	/// <summary>Whether the client requests symbolic references</summary>
	/// <value>true if the client requests symbolic references.</value>
	public bool Symrefs => symrefs;

	/// <summary>Whether the client requests tags to be peeled</summary>
	/// <value>true if the client requests tags to be peeled.</value>
	public bool Peel => peel;

	/// <summary>Get agent reported by the client</summary>
	/// <value>agent as reported by the client</value>
	public string Agent => agent;

	/// <summary>Get session-id reported by the client</summary>
	/// <value>session-id as reported by the client</value>
	public string ClientSID => clientSID;

	/// <summary>
	/// Get application-specific options provided by the client using
	/// --server-option.
	/// </summary>
	/// <value>
	/// application-specific options from the client as an unmodifiable
	///         list
	/// </value>
	/// <remarks>
	/// It returns just the content, without the "server-option=" prefix. E.g. a
	/// request with server-option=A and server-option=B lines returns the list
	/// [A, B].
	/// </remarks>
	public List<string> ServerOptions => serverOptions;

	/// <summary>Create builder</summary>
	/// <returns>A builder of <see cref="LsRefsV2Request"/>.</returns>
	public static LsRefsV2Request.Builder DoBuilder() {
		return new LsRefsV2Request.Builder();
	}

	/// <summary>A builder for <see cref="LsRefsV2Request"/>.</summary>
	public sealed class Builder {
		internal List<string> refPrefixes = Collections.EmptyList<string>();

		internal bool symrefs;

		internal bool peel;

		internal readonly List<string> serverOptions = new ArrayList<string>();

		internal string agent;

		internal string clientSID;

		internal Builder() {
		}

		/// <summary>Set ref prefixes</summary>
		/// <param name="value">ref prefix values</param>
		/// <returns>the Builder</returns>
		public LsRefsV2Request.Builder SetRefPrefixes(List<string> value) {
			refPrefixes = value;
			return this;
		}

		/// <summary>Set symrefs</summary>
		/// <param name="value">of symrefs</param>
		/// <returns>the Builder</returns>
		public LsRefsV2Request.Builder SetSymrefs(bool value) {
			symrefs = value;
			return this;
		}

		/// <summary>Set whether to peel tags</summary>
		/// <param name="value">of peel</param>
		/// <returns>the Builder</returns>
		public LsRefsV2Request.Builder SetPeel(bool value) {
			peel = value;
			return this;
		}

		/// <summary>
		/// Records an application-specific option supplied in a server-option
		/// line, for later retrieval with
		/// <see cref="LsRefsV2Request.ServerOptions"/>.
		/// </summary>
		/// <param name="value">
		/// the client-supplied server-option capability, without
		///            leading "server-option=".
		/// </param>
		/// <returns>this builder</returns>
		public LsRefsV2Request.Builder AddServerOption(string value) {
			serverOptions.Add(value);
			return this;
		}

		/// <summary>
		/// Value of an agent line received after the command and before the
		/// arguments. E.g. "agent=a.b.c/1.0" should set "a.b.c/1.0".
		/// </summary>
		/// <param name="value">
		/// the client-supplied agent capability, without leading
		///            "agent="
		/// </param>
		/// <returns>this builder</returns>
		public LsRefsV2Request.Builder SetAgent(string value) {
			agent = value;
			return this;
		}

		/// <summary>
		/// Value of a session-id line received after the command and before the
		/// arguments. E.g. "session-id=a.b.c" should set "a.b.c".
		/// </summary>
		/// <param name="value">
		/// the client-supplied session-id capability, without leading
		///            "session-id="
		/// </param>
		/// <returns>this builder</returns>
		public LsRefsV2Request.Builder SetClientSID(string value) {
			clientSID = value;
			return this;
		}

		/// <summary>Builds the request</summary>
		/// <returns>LsRefsV2Request the request</returns>
		public LsRefsV2Request Build() {
			return new LsRefsV2Request(Collections.UnmodifiableList<string>(refPrefixes), symrefs, peel, agent, Collections.UnmodifiableList<string>(serverOptions), clientSID);
		}
	}
}
