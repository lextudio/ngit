/*
 * Copyright (C) 2016, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Attributes;

using Sharpen;
using Repository = NGit.Repository;

/*
 * Registry for built-in filters
 *
 * @since 4.6
 */
public class FilterCommandRegistry {
	private static Map<string, FilterCommandFactory> filterCommandRegistry = new ConcurrentHashMap<string, FilterCommandFactory>();

	/*
	 * Register a {@link org.eclipse.jgit.attributes.FilterCommandFactory}
	 * responsible for creating
	 * {@link org.eclipse.jgit.attributes.FilterCommand}s for a certain command
	 * name. If the factory f1 is registered for the name "jgit://builtin/x"
	 * then a call to <code>getCommand("jgit://builtin/x", ...)</code> will call
	 * <code>f1(...)</code> to create a new instance of
	 * {@link org.eclipse.jgit.attributes.FilterCommand}
	 *
	 * @param filterCommandName
	 *            the command name for which this factory is registered
	 * @param factory
	 *            the factory responsible for creating
	 *            {@link org.eclipse.jgit.attributes.FilterCommand}s for the
	 *            specified name
	 * @return the previous factory associated with {@code commandName}, or
	 *         {@code null} if there was no mapping for {@code commandName}
	 */
	public static FilterCommandFactory Register(string filterCommandName, FilterCommandFactory factory) {
		return filterCommandRegistry.Put(filterCommandName, factory);
	}

	/*
	 * Unregister the {@link org.eclipse.jgit.attributes.FilterCommandFactory}
	 * registered for the given command name
	 *
	 * @param filterCommandName
	 *            the FilterCommandFactory's filter command name
	 * @return the previous factory associated with {@code filterCommandName},
	 *         or {@code null} if there was no mapping for {@code commandName}
	 */
	public static FilterCommandFactory Unregister(string filterCommandName) {
		return filterCommandRegistry.Remove(filterCommandName);
	}

	/*
	 * Check whether any
	 * {@link org.eclipse.jgit.attributes.FilterCommandFactory} is registered
	 * for a given command name
	 *
	 * @param filterCommandName
	 *            the name for which the registry should be checked
	 * @return {@code true} if any factory was registered for the name
	 */
	public static bool IsRegistered(string filterCommandName) {
		return filterCommandRegistry.ContainsKey(filterCommandName);
	}

	/*
	 * Get registered filter commands
	 *
	 * @return Set of commandNames for which a
	 *         {@link org.eclipse.jgit.attributes.FilterCommandFactory} is
	 *         registered
	 */
	public static Set<string> GetRegisteredFilterCommands() {
		return filterCommandRegistry.KeySet();
	}

	/*
	 * Create a new {@link org.eclipse.jgit.attributes.FilterCommand} for the
	 * given name. A factory must be registered for the name in advance.
	 *
	 * @param filterCommandName
	 *            The name for which a new
	 *            {@link org.eclipse.jgit.attributes.FilterCommand} should be
	 *            created
	 * @param db
	 *            the repository this command should work on
	 * @param in
	 *            the {@link java.io.InputStream} this
	 *            {@link org.eclipse.jgit.attributes.FilterCommand} should read
	 *            from
	 * @param out
	 *            the {@link java.io.OutputStream} this
	 *            {@link org.eclipse.jgit.attributes.FilterCommand} should write
	 *            to
	 * @return the command if a command could be created or <code>null</code> if
	 *         there was no factory registered for that name
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public static FilterCommand CreateFilterCommand(string filterCommandName, Repository db, InputStream @in, OutputStream @out) {
		FilterCommandFactory cf = filterCommandRegistry.Get(filterCommandName);
		return (cf == null) ? null : cf.Create(db, @in, @out);
	}
}
