/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2009, Matthias Sohn <matthias.sohn@sap.com>
 * Copyright (C) 2012, Research In Motion Limited and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using Config = NGit.Config;
using JGitText = NGit.Internal.JGitText;
using ObjectInserter = NGit.ObjectInserter;
using Repository = NGit.Repository;

/// <summary>A method of combining two or more trees together to form an output tree.</summary>
/// <remarks>
/// Different strategies may employ different techniques for deciding which paths
/// (and ObjectIds) to carry from the input trees into the final output tree.
/// </remarks>
public abstract class MergeStrategy {
	/// <summary>Simple strategy that sets the output tree to the first input tree.</summary>
	[Sharpen.JavaName("OURS")] public static readonly MergeStrategy Ours;

	//$NON-NLS-1$
	/// <summary>Simple strategy that sets the output tree to the second input tree.</summary>
	[Sharpen.JavaName("THEIRS")] public static readonly MergeStrategy Theirs;

	//$NON-NLS-1$
	/// <summary>Simple strategy to merge paths, without simultaneous edits.</summary>
	[Sharpen.JavaName("SIMPLE_TWO_WAY_IN_CORE")] public static readonly ThreeWayMergeStrategy SimpleTwoWayInCore;

	/// <summary>
	/// Simple strategy to merge paths. It tries to merge also contents. Multiple
	/// merge bases are not supported
	/// </summary>
	[Sharpen.JavaName("RESOLVE")] public static readonly ThreeWayMergeStrategy Resolve;

	/// <summary>
	/// Recursive strategy to merge paths. It tries to merge also contents.
	/// Multiple merge bases are supported
	/// </summary>
	[Sharpen.JavaName("RECURSIVE")] public static readonly ThreeWayMergeStrategy Recursive;

	[Sharpen.JavaName("STRATEGIES")] private static readonly HashMap<string, MergeStrategy> Strategies;

	/// <summary>Register a merge strategy so it can later be obtained by name.</summary>
	/// <param name="imp">the strategy to register.</param>
	/// <exception cref="System.ArgumentException">a strategy by the same name has already been registered.</exception>
	public static void Register(MergeStrategy imp) {
		Register(imp.Name, imp);
	}

	/// <summary>Register a merge strategy so it can later be obtained by name.</summary>
	/// <param name="name">name the strategy can be looked up under.</param>
	/// <param name="imp">the strategy to register.</param>
	/// <exception cref="System.ArgumentException">a strategy by the same name has already been registered.</exception>
	public static void Register(string name, MergeStrategy imp) {
		lock (typeof(MergeStrategy)) {
			if (Strategies.ContainsKey(name)) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().mergeStrategyAlreadyExistsAsDefault, name));
			}
			Strategies.Put(name, imp);
		}
	}

	/// <summary>Locate a strategy by name.</summary>
	/// <param name="name">name of the strategy to locate.</param>
	/// <returns>the strategy instance; null if no strategy matches the name.</returns>
	public static MergeStrategy Get(string name) {
		lock (typeof(MergeStrategy)) {
			return Strategies.Get(name);
		}
	}

	/// <summary>Get all registered strategies.</summary>
	/// <returns>
	/// the registered strategy instances. No inherit order is returned;
	///         the caller may modify (and/or sort) the returned array if
	///         necessary to obtain a reasonable ordering.
	/// </returns>
	public static MergeStrategy[] Get() {
		lock (typeof(MergeStrategy)) {
			MergeStrategy[] r = new MergeStrategy[Strategies.Size()];
			Strategies.Values().ToArray<MergeStrategy>(r);
			return r;
		}
	}

	/// <summary>Get default name of this strategy implementation.</summary>
	/// <value>default name of this strategy implementation.</value>
	public abstract string Name { get; }

	/// <summary>Create a new merge instance.</summary>
	/// <param name="db">
	/// repository database the merger will read from, and eventually
	///            write results back to.
	/// </param>
	/// <returns>the new merge instance which implements this strategy.</returns>
	public abstract Merger NewMerger(Repository db);

	/// <summary>Create a new merge instance.</summary>
	/// <param name="db">
	/// repository database the merger will read from, and eventually
	///            write results back to.
	/// </param>
	/// <param name="inCore">
	/// the merge will happen in memory, working folder will not be
	///            modified, in case of a non-trivial merge that requires manual
	///            resolution, the merger will fail.
	/// </param>
	/// <returns>the new merge instance which implements this strategy.</returns>
	public abstract Merger NewMerger(Repository db, bool inCore);

	/// <summary>Create a new merge instance.</summary>
	/// <param name="inserter">inserter to write results back to.</param>
	/// <param name="config">repo config for reading diff algorithm settings.</param>
	/// <returns>the new merge instance which implements this strategy.</returns>
	/// <remarks>
	/// The merge will happen in memory, working folder will not be modified, in
	/// case of a non-trivial merge that requires manual resolution, the merger
	/// will fail.
	/// </remarks>
	public abstract Merger NewMerger(ObjectInserter inserter, Config config);

	static MergeStrategy() {
		Ours = new StrategyOneSided("ours", 0);
		Theirs = new StrategyOneSided("theirs", 1);
		SimpleTwoWayInCore = new StrategySimpleTwoWayInCore();
		Resolve = new StrategyResolve();
		Recursive = new StrategyRecursive();
		Strategies = new HashMap<string, MergeStrategy>();
		{
			Register(Ours);
			Register(Theirs);
			Register(SimpleTwoWayInCore);
			Register(Resolve);
			Register(Recursive);
		}
	}
}
