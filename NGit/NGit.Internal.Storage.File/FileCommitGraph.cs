/*
 * Copyright (C) 2022, Tencent.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using CommitGraph = NGit.Internal.Storage.Commitgraph.CommitGraph;
using CommitGraphFormatException = NGit.Internal.Storage.Commitgraph.CommitGraphFormatException;
using CommitGraphLoader = NGit.Internal.Storage.Commitgraph.CommitGraphLoader;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;

/// <summary>Traditional file system for commit-graph.</summary>
/// <remarks>
/// This is the commit-graph file representation for a Git object database. Each
/// call to <c>FileCommitGraph.get()</c> will recheck for newer versions.
/// </remarks>
public class FileCommitGraph {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(FileCommitGraph));

	private readonly AtomicReference<FileCommitGraph.GraphSnapshot> baseGraph;

	/// <summary>Initialize a reference to an on-disk commit-graph.</summary>
	/// <param name="objectsDir">the location of the <c>objects</c> directory.</param>
	internal FileCommitGraph(File objectsDir) {
		this.baseGraph = new AtomicReference<FileCommitGraph.GraphSnapshot>(new FileCommitGraph.GraphSnapshot(new File(objectsDir, Constants.InfoCommitGraph)));
	}

	/// <summary>
	/// The method will first scan whether the ".git/objects/info/commit-graph"
	/// has been modified, if so, it will re-parse the file, otherwise it will
	/// return the same result as the last time.
	/// </summary>
	/// <returns>
	/// commit-graph or null if commit-graph file does not exist or
	///         corrupt.
	/// </returns>
	internal virtual CommitGraph Get() {
		FileCommitGraph.GraphSnapshot original = baseGraph.Get();
		lock (baseGraph) {
			FileCommitGraph.GraphSnapshot o;
			FileCommitGraph.GraphSnapshot n;
			do {
				o = baseGraph.Get();
				if (o != original) {
					// Another thread did the scan for us, while we
					// were blocked on the monitor above.
					//
					return o.CommitGraph;
				}
				n = o.Refresh();
				if (n == o) {
					return n.CommitGraph;
				}
			} while (!baseGraph.CompareAndSet(o, n));
			return n.CommitGraph;
		}
	}

	internal sealed class GraphSnapshot {
		internal readonly File file;

		internal readonly FileSnapshot snapshot;

		internal readonly global::NGit.Internal.Storage.Commitgraph.CommitGraph graph;

		internal GraphSnapshot(File file) : this(file, null, null) {
		}

		internal GraphSnapshot(File file, FileSnapshot snapshot, global::NGit.Internal.Storage.Commitgraph.CommitGraph graph) {
			this.file = file;
			this.snapshot = snapshot;
			this.graph = graph;
		}

		internal global::NGit.Internal.Storage.Commitgraph.CommitGraph CommitGraph => graph;

		internal FileCommitGraph.GraphSnapshot Refresh() {
			if (graph == null && !file.Exists()) {
				// commit-graph file didn't exist
				return this;
			}
			if (snapshot != null && !snapshot.IsModified(file)) {
				// commit-graph file was not modified
				return this;
			}
			return new FileCommitGraph.GraphSnapshot(file, FileSnapshot.Save(file), Open(file));
		}

		internal static global::NGit.Internal.Storage.Commitgraph.CommitGraph Open(File file) {
			try {
				return CommitGraphLoader.Open(file);
			}
			catch (System.IO.FileNotFoundException noFile) {
				// ignore if file do not exist
				return null;
			}
			catch (System.IO.IOException e) {
				if (e is CommitGraphFormatException) {
					Log.Warn(MessageFormat.Format(JGitText.Get().corruptCommitGraph, file), e);
				}
				else {
					Log.Error(MessageFormat.Format(JGitText.Get().exceptionWhileLoadingCommitGraph, file), e);
				}
				return null;
			}
		}
	}
}
