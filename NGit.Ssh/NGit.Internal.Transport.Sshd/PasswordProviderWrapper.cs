/*
 * Copyright (C) 2018, 2024 Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using CoreModuleProperties = SshdSharp.Core.CoreModuleProperties;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using IAttributeRepository = SshdSharp.Common.IAttributeRepository;
using IFilePasswordProvider = SshdSharp.Common.Config.Keys.IFilePasswordProvider;
using IKeyPasswordProvider = NGit.Transport.Sshd.IKeyPasswordProvider;
using INamedResource = SshdSharp.Common.INamedResource;
using ISessionContext = SshdSharp.Common.Session.ISessionContext;
using URIish = NGit.Transport.URIish;

/// <summary>
/// A bridge from sshd's <see cref="IFilePasswordProvider"/> to our per-session
/// <see cref="IKeyPasswordProvider"/> API.
/// </summary>
public class PasswordProviderWrapper : IFilePasswordProvider {
	[Sharpen.JavaName("STATE")] private static readonly IAttributeRepository.AttributeKey<PasswordProviderWrapper.PerSessionState> State = new IAttributeRepository.AttributeKey<PasswordProviderWrapper.PerSessionState>();

	internal class PerSessionState {
		internal Map<string, AtomicInteger> counts = new ConcurrentHashMap<string, AtomicInteger>();

		internal IKeyPasswordProvider @delegate;
	}

	private readonly Supplier<IKeyPasswordProvider> factory;

	private PasswordProviderWrapper.PerSessionState noSessionState;

	/// <summary>Creates a new <see cref="PasswordProviderWrapper"/>.</summary>
	/// <param name="factory">to use to create per-session <see cref="IKeyPasswordProvider"/>s</param>
	public PasswordProviderWrapper(Supplier<IKeyPasswordProvider> factory) {
		this.factory = factory;
	}

	private PasswordProviderWrapper.PerSessionState GetState(ISessionContext context) {
		PasswordProviderWrapper.PerSessionState state = context != null ? context.GetAttribute<PasswordProviderWrapper.PerSessionState>(State) : noSessionState;
		if (state == null) {
			state = new PasswordProviderWrapper.PerSessionState();
			state.@delegate = factory.Get();
			state.@delegate.SetAttempts(CoreModuleProperties.PasswordPrompts.RequiredDefault.IntValue());
			if (context != null) {
				context.SetAttribute<PasswordProviderWrapper.PerSessionState>(State, state);
			}
			else {
				noSessionState = state;
			}
		}
		return state;
	}

	public virtual string GetPassword(ISessionContext session, INamedResource resource, int attemptIndex) {
		string key = resource.Name;
		PasswordProviderWrapper.PerSessionState state = GetState(session);
		int attempt = state.counts.ComputeIfAbsent(key, new FunctionLambda<string, AtomicInteger>((_) => new AtomicInteger())).Get();
		char[] passphrase = state.@delegate.GetPassphrase(ToUri(key), attempt);
		if (passphrase == null) {
			return null;
		}
		try {
			return Strings.New(passphrase);
		}
		finally {
			Arrays.Fill(passphrase, '\u0000');
		}
	}

	public virtual IFilePasswordProvider.ResourceDecodeResult HandleDecodeAttemptResult(ISessionContext session, INamedResource resource, int retryIndex, string password, System.Exception err) {
		string key = resource.Name;
		PasswordProviderWrapper.PerSessionState state = GetState(session);
		AtomicInteger count = state.counts.Get(key);
		int numberOfAttempts = count == null ? 0 : count.IncrementAndGet();
		IFilePasswordProvider.ResourceDecodeResult result = null;
		try {
			if (state.@delegate.KeyLoaded(ToUri(key), numberOfAttempts, err)) {
				result = IFilePasswordProvider.ResourceDecodeResult.Retry;
			}
			else {
				result = IFilePasswordProvider.ResourceDecodeResult.Terminate;
			}
		}
		finally {
			if (result != IFilePasswordProvider.ResourceDecodeResult.Retry) {
				state.counts.Remove(key);
			}
		}
		return result;
	}

	/// <summary>
	/// Creates a <see cref="URIish"/> from a given string. The
	/// <see cref="CredentialsProvider"/> uses uris as resource identifications.
	/// </summary>
	/// <param name="resourceKey">to convert</param>
	/// <returns>the uri</returns>
	private URIish ToUri(string resourceKey) {
		try {
			return new URIish(resourceKey);
		}
		catch (URISyntaxException e) {
			return (new URIish()).SetPath(resourceKey);
			// Doesn't check!!
		}
	}
}
