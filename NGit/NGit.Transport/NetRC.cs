/*
 * Copyright (C) 2014, Alexey Kuznetsov <axet@me.com>
 *
 * This program and the accompanying materials are made available
 * under the terms of the Eclipse Distribution License v1.0 which
 * accompanies this distribution, is reproduced below, and is
 * available at http://www.eclipse.org/org/documents/edl-v10.php
 *
 * All rights reserved.
 *
 * Redistribution and use in source and binary forms, with or
 * without modification, are permitted provided that the following
 * conditions are met:
 *
 * - Redistributions of source code must retain the above copyright
 *   notice, this list of conditions and the following disclaimer.
 *
 * - Redistributions in binary form must reproduce the above
 *   copyright notice, this list of conditions and the following
 *   disclaimer in the documentation and/or other materials provided
 *   with the distribution.
 *
 * - Neither the name of the Eclipse Foundation, Inc. nor the
 *   names of its contributors may be used to endorse or promote
 *   products derived from this software without specific prior
 *   written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
 * OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT
 * NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
 * LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
 * CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT,
 * STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF
 * ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
 */
namespace NGit.Transport;

using Sharpen;
using FS = NGit.Util.FS;

/// <summary>NetRC file parser.</summary>
public class NetRC {
	internal static readonly Pattern NETRC = Pattern.Compile("(\\S+)");

	//$NON-NLS-1$
	/// <summary>
	/// 'default' netrc entry. This is the same as machine name except that
	/// default matches any name. There can be only one default token, and it
	/// must be after all machine tokens.
	/// </summary>
	internal const string DEFAULT_ENTRY = "default";

	//$NON-NLS-1$
	/// <summary>.netrc file entry</summary>
	public class NetRCEntry {
		/// <summary>login netrc entry</summary>
		public string login;

		/// <summary>password netrc entry</summary>
		public char[] password;

		/// <summary>machine netrc entry</summary>
		public string machine;

		/// <summary>account netrc entry</summary>
		public string account;

		/// <summary>
		/// macdef netrc entry. Defines a macro. This token functions like the
		/// ftp macdef command functions. A macro is defined with the specified
		/// name; its contents begins with the next .netrc line and continues
		/// until a null line (consecutive new-line characters) is encountered.
		/// If a macro named init is defined, it is automatically executed as the
		/// last step in the auto-login process.
		/// </summary>
		public string macdef;

		/// <summary>macro script body of macdef entry.</summary>
		public string macbody;

		/// <summary>Default constructor</summary>
		public NetRCEntry() {
		}

		internal virtual bool Complete() {
			return login != null && password != null && machine != null;
		}
	}

	private File netrc;

	private Instant lastModified;

	private Map<string, NetRC.NetRCEntry> hosts = new HashMap<string, NetRC.NetRCEntry>();

	internal sealed class TreeMap_1 : TreeMap<string, NetRC.State> {
		internal TreeMap_1() {
			Init_();
		}

		private void Init_() {
			{
				Put("machine", NetRC.State.MACHINE);
				//$NON-NLS-1$
				Put("login", NetRC.State.LOGIN);
				//$NON-NLS-1$
				Put("password", NetRC.State.PASSWORD);
				//$NON-NLS-1$
				Put(DEFAULT_ENTRY, NetRC.State.DEFAULT);
				Put("account", NetRC.State.ACCOUNT);
				//$NON-NLS-1$
				Put("macdef", NetRC.State.MACDEF);
				//$NON-NLS-1$
			}
		}
	}

	private static readonly TreeMap<string, NetRC.State> STATE = new TreeMap_1();

	internal class State : Sharpen.Enum {
		public static readonly State COMMAND = (State)new State().Init("COMMAND", 0);

		public static readonly State MACHINE = (State)new State().Init("MACHINE", 1);

		public static readonly State LOGIN = (State)new State().Init("LOGIN", 2);

		public static readonly State PASSWORD = (State)new State().Init("PASSWORD", 3);

		public static readonly State DEFAULT = (State)new State().Init("DEFAULT", 4);

		public static readonly State ACCOUNT = (State)new State().Init("ACCOUNT", 5);

		public static readonly State MACDEF = (State)new State().Init("MACDEF", 6);

		private static readonly State[] values_ = { COMMAND, MACHINE, LOGIN, PASSWORD, DEFAULT, ACCOUNT, MACDEF };

		public static State[] Values() {
			return (State[])values_.Clone();
		}

		public static State ValueOf(string name) {
			return (State)Sharpen.Enum.ValueOf(typeof(State), name);
		}
	}

	/// <summary>Constructor for NetRC.</summary>
	public NetRC() {
		netrc = GetDefaultFile();
		if (netrc != null) {
			Parse();
		}
	}

	/// <summary>Constructor for NetRC.</summary>
	/// <param name="netrc">the .netrc file</param>
	public NetRC(File netrc) {
		this.netrc = netrc;
		Parse();
	}

	private static File GetDefaultFile() {
		File home = FS.DETECTED.UserHome();
		File netrc = new File(home, ".netrc");
		//$NON-NLS-1$
		if (netrc.Exists()) {
			return netrc;
		}
		netrc = new File(home, "_netrc");
		//$NON-NLS-1$
		if (netrc.Exists()) {
			return netrc;
		}
		return null;
	}

	/// <summary>Get entry by host name</summary>
	/// <param name="host">the host name</param>
	/// <returns>entry associated with host name or null</returns>
	public virtual NetRC.NetRCEntry GetEntry(string host) {
		if (netrc == null) {
			return null;
		}
		if (!this.lastModified.Equals(FS.DETECTED.LastModifiedInstant(this.netrc))) {
			Parse();
		}
		NetRC.NetRCEntry entry = this.hosts.Get(host);
		if (entry == null) {
			entry = this.hosts.Get(DEFAULT_ENTRY);
		}
		return entry;
	}

	/// <summary>Get all entries collected from .netrc file</summary>
	/// <value>all entries collected from .netrc file</value>
	public virtual Collection<NetRC.NetRCEntry> Entries => hosts.Values();

	private void Parse() {
		this.hosts.Clear();
		this.lastModified = FS.DETECTED.LastModifiedInstant(this.netrc);
		try {
			using (BufferedReader r = new BufferedReader(new InputStreamReader(new FileInputStream(netrc), StandardCharsets.UTF_8)))
			{
				string line = null;
				NetRC.NetRCEntry entry = new NetRC.NetRCEntry();
				NetRC.State state = NetRC.State.COMMAND;
				string macbody = "";
				//$NON-NLS-1$
				Matcher matcher = NETRC.Matcher(Strings.Chars(""));
				//$NON-NLS-1$
				while ((line = r.ReadLine()) != null) {
					// reading macbody
					if (entry.macdef != null && entry.macbody == null) {
						if (line.Length == 0) {
							entry.macbody = macbody;
							macbody = "";
							//$NON-NLS-1$
							continue;
						}
						macbody += line + "\n";
						//$NON-NLS-1$;
						continue;
					}
					matcher.Reset(Strings.Chars(line));
					while (matcher.Find()) {
						string command = matcher.Group().ToLowerCase(Locale.ROOT);
						if (command.StartsWithOrdinal("#")) {
							//$NON-NLS-1$
							matcher.Reset(Strings.Chars(""));
							//$NON-NLS-1$
							continue;
						}
						state = STATE.Get(command);
						if (state == null) {
							state = NetRC.State.COMMAND;
						}
						switch (state.Ordinal()) {
						case 0 /* COMMAND */:
							break;
						case 5 /* ACCOUNT */:
							if (entry.account != null && entry.Complete()) {
								hosts.Put(entry.machine, entry);
								entry = new NetRC.NetRCEntry();
							}
							if (matcher.Find()) {
								entry.account = matcher.Group();
							}
							state = NetRC.State.COMMAND;
							break;
						case 2 /* LOGIN */:
							if (entry.login != null && entry.Complete()) {
								hosts.Put(entry.machine, entry);
								entry = new NetRC.NetRCEntry();
							}
							if (matcher.Find()) {
								entry.login = matcher.Group();
							}
							state = NetRC.State.COMMAND;
							break;
						case 3 /* PASSWORD */:
							if (entry.password != null && entry.Complete()) {
								hosts.Put(entry.machine, entry);
								entry = new NetRC.NetRCEntry();
							}
							if (matcher.Find()) {
								entry.password = matcher.Group().ToCharArray();
							}
							state = NetRC.State.COMMAND;
							break;
						case 4 /* DEFAULT */:
							if (entry.machine != null && entry.Complete()) {
								hosts.Put(entry.machine, entry);
								entry = new NetRC.NetRCEntry();
							}
							entry.machine = DEFAULT_ENTRY;
							state = NetRC.State.COMMAND;
							break;
						case 6 /* MACDEF */:
							if (entry.macdef != null && entry.Complete()) {
								hosts.Put(entry.machine, entry);
								entry = new NetRC.NetRCEntry();
							}
							if (matcher.Find()) {
								entry.macdef = matcher.Group();
							}
							state = NetRC.State.COMMAND;
							break;
						case 1 /* MACHINE */:
							if (entry.machine != null && entry.Complete()) {
								hosts.Put(entry.machine, entry);
								entry = new NetRC.NetRCEntry();
							}
							if (matcher.Find()) {
								entry.machine = matcher.Group();
							}
							state = NetRC.State.COMMAND;
							break;
						}
					}
				}
				// reading macbody on EOF
				if (entry.macdef != null && entry.macbody == null) {
					entry.macbody = macbody;
				}
				if (entry.Complete()) {
					hosts.Put(entry.machine, entry);
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
		}
	}
}
