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

/// <summary>Registry for built-in filters</summary>
public class FilterCommandRegistry {
	private static Map<string, IFilterCommandFactory> filterCommandRegistry = new ConcurrentHashMap<string, IFilterCommandFactory>();

	/// <summary>
	/// Register a <see cref="IFilterCommandFactory"/>
	/// responsible for creating
	/// <see cref="FilterCommand"/>s for a certain command
	/// name. If the factory f1 is registered for the name "jgit://builtin/x"
	/// then a call to <c>getCommand("jgit://builtin/x", ...)</c> will call
	/// <c>f1(...)</c> to create a new instance of
	/// <see cref="FilterCommand"/>
	/// </summary>
	/// <param name="filterCommandName">the command name for which this factory is registered</param>
	/// <param name="factory">
	/// the factory responsible for creating
	///            <see cref="FilterCommand"/>s for the
	///            specified name
	/// </param>
	/// <returns>
	/// the previous factory associated with <c>commandName</c>, or
	///         <c>null</c> if there was no mapping for <c>commandName</c>
	/// </returns>
	public static IFilterCommandFactory Register(string filterCommandName, IFilterCommandFactory factory) {
		return filterCommandRegistry.Put(filterCommandName, factory);
	}

	/// <summary>
	/// Unregister the <see cref="IFilterCommandFactory"/>
	/// registered for the given command name
	/// </summary>
	/// <param name="filterCommandName">the FilterCommandFactory's filter command name</param>
	/// <returns>
	/// the previous factory associated with <c>filterCommandName</c>,
	///         or <c>null</c> if there was no mapping for <c>commandName</c>
	/// </returns>
	public static IFilterCommandFactory Unregister(string filterCommandName) {
		return filterCommandRegistry.Remove(filterCommandName);
	}

	/// <summary>
	/// Check whether any
	/// <see cref="IFilterCommandFactory"/> is registered
	/// for a given command name
	/// </summary>
	/// <param name="filterCommandName">the name for which the registry should be checked</param>
	/// <returns><c>true</c> if any factory was registered for the name</returns>
	public static bool IsRegistered(string filterCommandName) {
		return filterCommandRegistry.ContainsKey(filterCommandName);
	}

	/// <summary>Get registered filter commands</summary>
	/// <returns>
	/// Set of commandNames for which a
	///         <see cref="IFilterCommandFactory"/> is
	///         registered
	/// </returns>
	public static Set<string> GetRegisteredFilterCommands() {
		return filterCommandRegistry.KeySet();
	}

	/// <summary>
	/// Create a new <see cref="FilterCommand"/> for the
	/// given name. A factory must be registered for the name in advance.
	/// </summary>
	/// <param name="filterCommandName">
	/// The name for which a new
	///            <see cref="FilterCommand"/> should be
	///            created
	/// </param>
	/// <param name="db">the repository this command should work on</param>
	/// <param name="in">
	/// the <c>java.io.InputStream</c> this
	///            <see cref="FilterCommand"/> should read
	///            from
	/// </param>
	/// <param name="out">
	/// the <c>java.io.OutputStream</c> this
	///            <see cref="FilterCommand"/> should write
	///            to
	/// </param>
	/// <returns>
	/// the command if a command could be created or <c>null</c> if
	///         there was no factory registered for that name
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static FilterCommand CreateFilterCommand(string filterCommandName, Repository db, InputStream @in, OutputStream @out) {
		IFilterCommandFactory cf = filterCommandRegistry.Get(filterCommandName);
		return (cf == null) ? null : cf.Create(db, @in, @out);
	}
}
