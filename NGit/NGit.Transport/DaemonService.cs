/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Config = NGit.Config;
using Repository = NGit.Repository;

/// <summary>
/// A service exposed by <see cref="Daemon"/> over anonymous
/// <c>git://</c>.
/// </summary>
public abstract class DaemonService {
	private readonly string command;

	private readonly Config.ISectionParser<DaemonService.ServiceConfig> configKey;

	private bool enabled;

	private bool overridable;

	internal DaemonService(string cmdName, string cfgName) {
		command = cmdName.StartsWithOrdinal("git-") ? cmdName : "git-" + cmdName;
		//$NON-NLS-1$ //$NON-NLS-2$
		configKey = new Config.SectionParserLambda<DaemonService.ServiceConfig>((cfg) => new DaemonService.ServiceConfig(this, cfg, cfgName));
		overridable = true;
	}

	internal class ServiceConfig {
		internal readonly bool enabled;

		internal ServiceConfig(DaemonService service, Config cfg, string name) {
			enabled = cfg.GetBoolean("daemon", name, service.IsEnabled);
			//$NON-NLS-1$
		}
	}

	/// <summary>Whether this service is enabled for invocation.</summary>
	/// <value>whether this service is enabled for invocation.</value>
	public virtual bool IsEnabled {
		get {
			return enabled;
		}
		set {
			enabled = value;
		}
	}

	/* @return can this service be configured in the repository config file? */
	/// <summary>Whether this service can be configured in the repository config file</summary>
	/// <value>
	/// whether this service can be configured in the repository config
	///         file
	/// </value>
	public virtual bool IsOverridable {
		get {
			return overridable;
		}
		set {
			overridable = value;
		}
	}

	/// <summary>Get name of the command requested by clients.</summary>
	/// <value>name of the command requested by clients.</value>
	public virtual string CommandName => command;

	/// <summary>Determine if this service can handle the requested command.</summary>
	/// <param name="commandLine">input line from the client.</param>
	/// <returns>true if this command can accept the given command line.</returns>
	public virtual bool Handles(string commandLine) {
		return command.Length + 1 < commandLine.Length && commandLine[command.Length] == ' ' && commandLine.StartsWithOrdinal(command);
	}

	internal virtual void Execute(DaemonClient client, string commandLine, Collection<string> extraParameters) {
		string name = commandLine.Substring(command.Length + 1);
		try {
			using (Repository db = client.Daemon.OpenRepository(client, name))
			{
				if (IsEnabledFor(db)) {
					Execute(client, db, extraParameters);
				}
			}
		}
		catch (ServiceMayNotContinueException e) {
			// An error when opening the repo means the client is expecting a ref
			// advertisement, so use that style of error.
			PacketLineOut pktOut = new PacketLineOut(client.OutputStream);
			pktOut.WriteString("ERR " + e.Message + "\n");
			//$NON-NLS-1$ //$NON-NLS-2$
		}
	}

	private bool IsEnabledFor(Repository db) {
		if (IsOverridable) {
			return db.GetConfig().Get<DaemonService.ServiceConfig>(configKey).enabled;
		}
		return IsEnabled;
	}

	protected internal abstract void Execute(DaemonClient client, Repository db, Collection<string> extraParameters);
}
