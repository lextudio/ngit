/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using AuthorizedKeyEntry = SshdSharp.Common.Config.Keys.AuthorizedKeyEntry;
using HostPatternValue = SshdSharp.Client.Config.Hosts.HostPatternValue;
using HostPatternsHolder = SshdSharp.Client.Config.Hosts.HostPatternsHolder;
using KnownHostEntry = SshdSharp.Client.Config.Hosts.KnownHostEntry;
using KnownHostHashValue = SshdSharp.Client.Config.Hosts.KnownHostHashValue;
using PublicKeyEntry = SshdSharp.Common.Config.Keys.PublicKeyEntry;

/// <summary>
/// Apache MINA sshd 2.0.0 KnownHostEntry cannot read a host entry line like
/// "host:port ssh-rsa &lt;key&gt;"; it complains about an illegal character in
/// the host name (correct would be "[host]:port"). The default known_hosts
/// reader also aborts reading on the first error.
/// </summary>
/// <remarks>
/// This reader is a bit more robust and tries to handle this case if there is
/// only one colon (otherwise it might be an IPv6 address (without port)), and it
/// skips and logs invalid entries, but still returns all other valid entries
/// from the file.
/// </remarks>
public class KnownHostEntryReader {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(KnownHostEntryReader));

	private KnownHostEntryReader() {
		// No instantiation
	}

	/// <summary>
	/// Reads a known_hosts file and returns all valid entries. Invalid entries
	/// are skipped (and a message is logged).
	/// </summary>
	/// <param name="path">of the file to read</param>
	/// <returns>a <c>List</c> of all valid entries read from the file</returns>
	/// <exception cref="System.IO.IOException">if the file cannot be read.</exception>
	public static List<KnownHostEntry> ReadFromFile(Path path) {
		List<KnownHostEntry> result = new ArrayList<KnownHostEntry>();
		using (BufferedReader r = Files.NewBufferedReader(path, StandardCharsets.UTF_8))
		{
			r.Lines().ForEachOrdered(new ConsumerLambda<string>((l) => {
				if (l == null) {
					return;
				}
				string line = Clean(l);
				if (line.IsEmpty()) {
					return;
				}
				try {
					KnownHostEntry entry = ParseHostEntry(line);
					if (entry != null) {
						result.Add(entry);
					}
					else {
						Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsInvalidLine, path, line));
					}
				}
				catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
					Log.Warn(MessageFormat.Format(SshdText.Get().knownHostsInvalidLine, path, line), e);
				}
			}));
		}
		return result;
	}

	private static string Clean(string line) {
		int i = line.IndexOfOrdinal('#');
		return i < 0 ? line.TrimAscii() : line.SubstringTo(0, i).TrimAscii();
	}

	internal static KnownHostEntry ParseHostEntry(string line) {
		KnownHostEntry entry = new KnownHostEntry();
		entry.ConfigLine = line;
		string tmp = line;
		int i = 0;
		if (tmp[0] == KnownHostEntry.MarkerIndicator) {
			// A marker
			i = tmp.IndexOfOrdinal(' ', 1);
			if (i < 0) {
				return null;
			}
			entry.Marker = tmp.SubstringTo(1, i);
			tmp = tmp.Substring(i + 1).TrimAscii();
		}
		i = tmp.IndexOfOrdinal(' ');
		if (i < 0) {
			return null;
		}
		// Hash, or host patterns
		if (tmp[0] == KnownHostHashValue.HashedHostDelimiter) {
			// Hashed host entry
			KnownHostHashValue hash = KnownHostHashValue.Parse(tmp.SubstringTo(0, i));
			if (hash == null) {
				return null;
			}
			entry.HashedEntry = hash;
			entry.Patterns = null;
		}
		else {
			Collection<HostPatternValue> patterns = ParsePatterns(tmp.SubstringTo(0, i));
			if (patterns == null || patterns.IsEmpty()) {
				return null;
			}
			entry.HashedEntry = null;
			entry.Patterns = patterns;
		}
		tmp = tmp.Substring(i + 1).TrimAscii();
		AuthorizedKeyEntry key = PublicKeyEntry.ParsePublicKeyEntry<AuthorizedKeyEntry>(new AuthorizedKeyEntry(), tmp);
		if (key == null) {
			return null;
		}
		entry.KeyEntry = key;
		return entry;
	}

	private static Collection<HostPatternValue> ParsePatterns(string text) {
		if (text.IsEmpty()) {
			return null;
		}
		List<string> items = Arrays.Stream<string>(text.SplitRegex(",")).Filter(new PredicateLambda<string>((item) => item != null && !item.IsEmpty())).Map<string>(new FunctionLambda<string, string>((item) => {
			if (HostPatternsHolder.NonStandardPortPatternEnclosureStartDelim == item[0]) {
				return item;
			}
			int firstColon = item.IndexOfOrdinal(':');
			if (firstColon < 0) {
				return item;
			}
			int secondColon = item.IndexOfOrdinal(':', firstColon + 1);
			if (secondColon > 0) {
				// Assume an IPv6 address (without port).
				return item;
			}
			// We have "host:port", should be "[host]:port"
			return HostPatternsHolder.NonStandardPortPatternEnclosureStartDelim + item.SubstringTo(0, firstColon) + HostPatternsHolder.NonStandardPortPatternEnclosureEndDelim + item.Substring(firstColon);
		})).Collect<List<string>, object>(Collectors.ToList<string>());
		return items.IsEmpty() ? null : HostPatternsHolder.ParsePatterns(items);
	}
}
