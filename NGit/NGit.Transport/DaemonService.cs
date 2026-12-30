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

/*
 * A service exposed by {@link org.eclipse.jgit.transport.Daemon} over anonymous
 * <code>git://</code>.
 */
public abstract class DaemonService {
	private readonly string command;

	private readonly Config.SectionParser<DaemonService.ServiceConfig> configKey;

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
			enabled = cfg.GetBoolean("daemon", name, service.IsEnabled());
			//$NON-NLS-1$
		}
	}

	/*
	 * Whether this service is enabled for invocation.
	 *
	 * @return whether this service is enabled for invocation.
	 */
	public virtual bool IsEnabled() {
		return enabled;
	}

	/*
	 * Set if it is allowed to use this service
	 *
	 * @param on
	 *            {@code true} to allow this service to be used; {@code false}
	 *            to deny it.
	 */
	public virtual void SetEnabled(bool on) {
		enabled = on;
	}

	/* @return can this service be configured in the repository config file? */
	/*
	 * Whether this service can be configured in the repository config file
	 *
	 * @return whether this service can be configured in the repository config
	 *         file
	 */
	public virtual bool IsOverridable() {
		return overridable;
	}

	/*
	 * Whether to permit repositories to override this service's enabled state
	 * with the <code>daemon.servicename</code> config setting.
	 *
	 * @param on
	 *            {@code true} to permit repositories to override this service's
	 *            enabled state with the <code>daemon.servicename</code> config
	 *            setting.
	 */
	public virtual void SetOverridable(bool on) {
		overridable = on;
	}

	/*
	 * Get name of the command requested by clients.
	 *
	 * @return name of the command requested by clients.
	 */
	public virtual string GetCommandName() {
		return command;
	}

	/*
	 * Determine if this service can handle the requested command.
	 *
	 * @param commandLine
	 *            input line from the client.
	 * @return true if this command can accept the given command line.
	 */
	public virtual bool Handles(string commandLine) {
		return command.Length + 1 < commandLine.Length && commandLine[command.Length] == ' ' && commandLine.StartsWithOrdinal(command);
	}

	internal virtual void Execute(DaemonClient client, string commandLine, Collection<string> extraParameters) {
		string name = commandLine.Substring(command.Length + 1);
		try {
			using (Repository db = client.GetDaemon().OpenRepository(client, name))
			{
				if (IsEnabledFor(db)) {
					Execute(client, db, extraParameters);
				}
			}
		}
		catch (ServiceMayNotContinueException e) {
			// An error when opening the repo means the client is expecting a ref
			// advertisement, so use that style of error.
			PacketLineOut pktOut = new PacketLineOut(client.GetOutputStream());
			pktOut.WriteString("ERR " + e.Message + "\n");
			//$NON-NLS-1$ //$NON-NLS-2$
		}
	}

	private bool IsEnabledFor(Repository db) {
		if (IsOverridable()) {
			return db.GetConfig().Get<DaemonService.ServiceConfig>(configKey).enabled;
		}
		return IsEnabled();
	}

	protected internal abstract void Execute(DaemonClient client, Repository db, Collection<string> extraParameters);
}
