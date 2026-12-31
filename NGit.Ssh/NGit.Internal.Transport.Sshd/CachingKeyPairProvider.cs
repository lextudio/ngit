/*
 * Copyright (C) 2018, 2022 Thomas Wolf <thomas.wolf@paranor.ch> and others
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
using ClientSession = SshdSharp.Client.Session.ClientSession;
using FileKeyPairProvider = SshdSharp.Common.Keyprovider.FileKeyPairProvider;
using KeyCache = NGit.Transport.Sshd.KeyCache;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using NamedResource = SshdSharp.Common.NamedResource;
using SecurityUtils = SshdSharp.Common.Util.Security.SecurityUtils;
using SessionContext = SshdSharp.Common.Session.SessionContext;

/// <summary>A <see cref="FileKeyPairProvider"/> that uses an external <see cref="KeyCache"/>.</summary>
public class CachingKeyPairProvider : FileKeyPairProvider, Iterable<KeyPair> {
	/// <summary>
	/// An attribute set on the <see cref="SessionContext"/> recording loaded keys by
	/// fingerprint. This enables us to provide nicer output by showing key
	/// paths, if possible. Users can identify key identities used easier by
	/// filename than by fingerprint.
	/// </summary>
	[Sharpen.JavaName("KEY_PATHS_BY_FINGERPRINT")] public static readonly AttributeRepository.AttributeKey<Map<string, Path>> KeyPathsByFingerprint = new AttributeRepository.AttributeKey<Map<string, Path>>();

	private readonly KeyCache cache;

	/// <summary>
	/// Creates a new <see cref="CachingKeyPairProvider"/> using the given
	/// <see cref="KeyCache"/>. If the cache is <c>null</c>, this is a simple
	/// <see cref="FileKeyPairProvider"/>.
	/// </summary>
	/// <param name="paths">to load keys from</param>
	/// <param name="cache">to use, may be <c>null</c> if no external caching is desired</param>
	public CachingKeyPairProvider(List<Path> paths, KeyCache cache) : base(paths) {
		this.cache = cache;
	}

	public virtual global::Sharpen.Iterator<KeyPair> Iterator() {
		return Iterator(null);
	}

	private global::Sharpen.Iterator<KeyPair> Iterator(SessionContext session) {
		Collection<Path> resources = Paths;
		if (resources.IsEmpty()) {
			return Collections.EmptyListIterator<KeyPair>();
		}
		return new CachingKeyPairProvider.CancellingKeyPairIterator(this, session, resources);
	}

	public override Iterable<KeyPair> LoadKeys(SessionContext session) {
		return new IterableLambda<KeyPair>(() => Iterator(session));
	}

	internal static string GetKeyId(ClientSession session, KeyPair identity) {
		string fingerprint = KeyUtils.GetFingerPrint(identity.GetPublic());
		Map<string, Path> registered = session.GetAttribute<Map<string, Path>>(KeyPathsByFingerprint);
		if (registered != null) {
			Path path = registered.Get(fingerprint);
			if (path != null) {
				Path home = session.ResolveAttribute<Path>(JGitSshClient.HomeDirectory);
				if (home != null && path.StartsWith(home)) {
					try {
						path = home.Relativize(path);
						string pathString = path.ToString();
						if (!pathString.IsEmpty()) {
							return "~" + File.separator + pathString;
							//$NON-NLS-1$
						}
					}
					catch (System.ArgumentException e) {
						// Cannot be relativized. Ignore, and work with the
						// original path
					}
				}
				return path.ToString();
			}
		}
		return fingerprint;
	}

	private KeyPair LoadKey(SessionContext session, Path path) {
		if (!Files.Exists(path)) {
			log.Warn(MessageFormat.Format(SshdText.Get().identityFileNotFound, path));
			return null;
		}
		global::SshdSharp.Common.Util.Io.Resource.IoResource<object> resource = GetIoResource(session, path);
		if (cache == null) {
			return LoadKey(session, resource, path, PasswordFinder);
		}
		System.Exception[] t = new System.Exception[] { null };
		KeyPair key = cache.Get(path, new FunctionLambda<Path, KeyPair>((p) => {
			try {
				return LoadKey(session, resource, p, PasswordFinder);
			}
			catch (System.IO.IOException e) {
				t[0] = e;
				return null;
			}
			catch (GeneralSecurityException e) {
				t[0] = e;
				return null;
			}
		}));
		if (t[0] != null) {
			if (t[0] is CancellationException) {
				throw (CancellationException)t[0];
			}
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().keyLoadFailed, resource), t[0]);
		}
		return key;
	}

	private KeyPair LoadKey(SessionContext session, NamedResource resource, Path path, global::SshdSharp.Common.Config.Keys.FilePasswordProvider passwordProvider) {
		using (InputStream stream = Files.NewInputStream(path))
		{
			Iterable<KeyPair> ids = SecurityUtils.LoadKeyPairIdentities(session, resource, stream, passwordProvider);
			if (ids == null) {
				throw new InvalidKeyException(MessageFormat.Format(SshdText.Get().identityFileNoKey, path));
			}
			global::Sharpen.Iterator<KeyPair> keys = ids.Iterator();
			if (!keys.HasNext()) {
				throw new InvalidKeyException(MessageFormat.Format(SshdText.Get().identityFileUnsupportedFormat, path));
			}
			KeyPair result = keys.Next();
			PublicKey pk = result.GetPublic();
			if (pk != null) {
				Map<string, Path> registered = session.GetAttribute<Map<string, Path>>(KeyPathsByFingerprint);
				if (registered == null) {
					registered = new HashMap<string, Path>();
					session.SetAttribute<Map<string, Path>>(KeyPathsByFingerprint, registered);
				}
				registered.Put(KeyUtils.GetFingerPrint(pk), path);
			}
			if (keys.HasNext()) {
				log.Warn(MessageFormat.Format(SshdText.Get().identityFileMultipleKeys, path));
				keys.ForEachRemaining(new ConsumerLambda<KeyPair>((k) => {
					PrivateKey priv = k.GetPrivate();
					if (priv != null) {
						try {
							priv.Destroy();
						}
						catch (DestroyFailedException e) {
							// Ignore
						}
					}
				}));
			}
			return result;
		}
	}

	internal class CancellingKeyPairIterator : global::Sharpen.Iterator<KeyPair> {
		internal readonly SessionContext context;

		internal readonly global::Sharpen.Iterator<Path> paths;

		internal KeyPair nextItem;

		internal bool nextSet;

		public CancellingKeyPairIterator(CachingKeyPairProvider outer_, SessionContext session, Collection<Path> resources) {
			this.outer_ = outer_;
			List<Path> copy = new ArrayList<Path>(resources.Size());
			copy.AddAll(resources);
			paths = copy.Iterator();
			context = session;
		}

		public virtual bool HasNext() {
			if (nextSet) {
				return nextItem != null;
			}
			nextSet = true;
			while (nextItem == null && paths.HasNext()) {
				try {
					nextItem = outer_.LoadKey(context, paths.Next());
				}
				catch (CancellationException cancelled) {
					throw cancelled;
				}
				catch (System.Exception other) when (!Sharpen.Throwables.IsError(other)) {
					outer_.log.Warn(other.Message, other);
				}
			}
			return nextItem != null;
		}

		public virtual KeyPair Next() {
			if (!nextSet && !HasNext()) {
				throw new NoSuchElementException();
			}
			KeyPair result = nextItem;
			nextItem = null;
			nextSet = false;
			if (result == null) {
				throw new NoSuchElementException();
			}
			return result;
		}

		internal readonly CachingKeyPairProvider outer_;
	}
}
