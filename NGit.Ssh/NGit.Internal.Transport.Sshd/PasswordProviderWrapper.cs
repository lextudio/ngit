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
using AttributeRepository = SshdSharp.Common.AttributeRepository;
using CoreModuleProperties = SshdSharp.Core.CoreModuleProperties;
using FilePasswordProvider = SshdSharp.Common.Config.Keys.FilePasswordProvider;
using KeyPasswordProvider = NGit.Transport.Sshd.KeyPasswordProvider;
using NamedResource = SshdSharp.Common.NamedResource;
using SessionContext = SshdSharp.Common.Session.SessionContext;
using URIish = NGit.Transport.URIish;

/*
 * A bridge from sshd's {@link FilePasswordProvider} to our per-session
 * {@link KeyPasswordProvider} API.
 */
public class PasswordProviderWrapper : FilePasswordProvider {
	private static readonly AttributeRepository.AttributeKey<PasswordProviderWrapper.PerSessionState> STATE = new AttributeRepository.AttributeKey<PasswordProviderWrapper.PerSessionState>();

	internal class PerSessionState {
		internal Map<string, AtomicInteger> counts = new ConcurrentHashMap<string, AtomicInteger>();

		internal KeyPasswordProvider @delegate;
	}

	private readonly Supplier<KeyPasswordProvider> factory;

	private PasswordProviderWrapper.PerSessionState noSessionState;

	/*
	 * Creates a new {@link PasswordProviderWrapper}.
	 *
	 * @param factory
	 *            to use to create per-session {@link KeyPasswordProvider}s
	 */
	public PasswordProviderWrapper(Supplier<KeyPasswordProvider> factory) {
		this.factory = factory;
	}

	private PasswordProviderWrapper.PerSessionState GetState(SessionContext context) {
		PasswordProviderWrapper.PerSessionState state = context != null ? context.GetAttribute<PasswordProviderWrapper.PerSessionState>(STATE) : noSessionState;
		if (state == null) {
			state = new PasswordProviderWrapper.PerSessionState();
			state.@delegate = factory.Get();
			state.@delegate.SetAttempts(CoreModuleProperties.PASSWORD_PROMPTS.GetRequiredDefault().IntValue());
			if (context != null) {
				context.SetAttribute<PasswordProviderWrapper.PerSessionState>(STATE, state);
			}
			else {
				noSessionState = state;
			}
		}
		return state;
	}

	public virtual string GetPassword(SessionContext session, NamedResource resource, int attemptIndex) {
		string key = resource.GetName();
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

	public virtual FilePasswordProvider.ResourceDecodeResult HandleDecodeAttemptResult(SessionContext session, NamedResource resource, int retryIndex, string password, System.Exception err) {
		string key = resource.GetName();
		PasswordProviderWrapper.PerSessionState state = GetState(session);
		AtomicInteger count = state.counts.Get(key);
		int numberOfAttempts = count == null ? 0 : count.IncrementAndGet();
		FilePasswordProvider.ResourceDecodeResult result = null;
		try {
			if (state.@delegate.KeyLoaded(ToUri(key), numberOfAttempts, err)) {
				result = FilePasswordProvider.ResourceDecodeResult.RETRY;
			}
			else {
				result = FilePasswordProvider.ResourceDecodeResult.TERMINATE;
			}
		}
		finally {
			if (result != FilePasswordProvider.ResourceDecodeResult.RETRY) {
				state.counts.Remove(key);
			}
		}
		return result;
	}

	/*
	 * Creates a {@link URIish} from a given string. The
	 * {@link CredentialsProvider} uses uris as resource identifications.
	 *
	 * @param resourceKey
	 *            to convert
	 * @return the uri
	 */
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
