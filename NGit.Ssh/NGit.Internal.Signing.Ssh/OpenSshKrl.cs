/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Signing.Ssh;

using Sharpen;
using IO = NGit.Util.IO;
using IOpenSshCertificate = SshdSharp.Common.Config.Keys.IOpenSshCertificate;
using ModifiableFileWatcher = SshdSharp.Common.Util.Io.ModifiableFileWatcher;
using PublicKeyEntry = SshdSharp.Common.Config.Keys.PublicKeyEntry;

/// <summary>
/// An implementation of an OpenSSH key revocation list (KRL), either a binary
/// KRL or a simple list of public keys.
/// </summary>
internal class OpenSshKrl : ModifiableFileWatcher {
	internal sealed class State {
		internal readonly Set<string> keys;

		internal readonly OpenSshBinaryKrl krl;

		internal State(Set<string> keys, OpenSshBinaryKrl krl) {
			this.keys = keys;
			this.krl = krl;
		}

		/// <returns>keys</returns>
		public Set<string> Keys() {
			return keys;
		}

		/// <returns>krl</returns>
		public OpenSshBinaryKrl Krl() {
			return krl;
		}

		public override bool Equals(object o) {
			if (!(o is OpenSshKrl.State)) {
				return false;
			}
			OpenSshKrl.State other = (OpenSshKrl.State)o;
			return true && Objects.Equals(keys, other.keys) && Objects.Equals(krl, other.krl);
		}

		public override int GetHashCode() {
			return Objects.Hash(keys, krl);
		}

		public override string ToString() {
			return "State[" + "keys=" + keys + ", krl=" + krl + "]";
		}
	}

	private OpenSshKrl.State state;

	public OpenSshKrl(global::Sharpen.Path path) : base(path) {
		state = new OpenSshKrl.State(Set.Of<string>(), null);
	}

	public virtual bool IsRevoked(PublicKey key) {
		OpenSshKrl.State current = Refresh();
		return IsRevoked(current, key);
	}

	private bool IsRevoked(OpenSshKrl.State current, PublicKey key) {
		if (key is IOpenSshCertificate cert) {
			OpenSshBinaryKrl krl = current.Krl();
			if (krl != null && krl.IsRevoked(cert)) {
				return true;
			}
			if (IsRevoked(current, cert.CaPubKey) || IsRevoked(current, cert.CertPubKey)) {
				return true;
			}
			return false;
		}
		OpenSshBinaryKrl krl_1 = current.Krl();
		if (krl_1 != null) {
			return krl_1.IsRevoked(key);
		}
		return current.Keys().Contains(PublicKeyEntry.ToString(key));
	}

	private OpenSshKrl.State Refresh() {
		lock (this) {
			if (CheckReloadRequired()) {
				UpdateReloadAttributes();
				try {
					state = Reload(Path);
				}
				catch (NoSuchFileException e) {
					// File disappeared
					ResetReloadAttributes();
					state = new OpenSshKrl.State(Set.Of<string>(), null);
				}
			}
			return state;
		}
	}

	private static OpenSshKrl.State Reload(global::Sharpen.Path path) {
		using (BufferedInputStream @in = new BufferedInputStream(Files.NewInputStream(path)))
		{
			byte[] magic = new byte[OpenSshBinaryKrl.Magic.Length];
			@in.Mark(magic.Length);
			IO.ReadFully(@in, magic);
			if (Arrays.Equals(magic, OpenSshBinaryKrl.Magic)) {
				return new OpenSshKrl.State(null, OpenSshBinaryKrl.Load(@in, true));
			}
			// Otherwise try reading it textually
			@in.Reset();
			return LoadTextKrl(@in);
		}
	}

	private static OpenSshKrl.State LoadTextKrl(InputStream @in) {
		Set<string> keys = new HashSet<string>();
		using (BufferedReader r = new BufferedReader(new InputStreamReader(@in, StandardCharsets.UTF_8)))
		{
			string line;
			for (; ; ) {
				line = r.ReadLine();
				if (line == null) {
					break;
				}
				line = line.Strip();
				if (line.IsEmpty() || line[0] == '#') {
					continue;
				}
				keys.Add(AllowedSigners.ParsePublicKey(line, 0));
			}
		}
		return new OpenSshKrl.State(keys, null);
	}
}
