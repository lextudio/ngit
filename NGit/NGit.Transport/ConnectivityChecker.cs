/*
 * Copyright (c) 2019, Google LLC  and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using IProgressMonitor = NGit.IProgressMonitor;
using ObjectId = NGit.ObjectId;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Checks that a received pack only depends on objects which are reachable from
/// a defined set of references.
/// </summary>
[Sharpen.JavaName("ConnectivityChecker")]
public interface IConnectivityChecker {
	/// <summary>Checks connectivity of the commit graph after pack uploading.</summary>
	/// <param name="connectivityCheckInfo">Input for the connectivity check.</param>
	/// <param name="haves">Set of references known for client.</param>
	/// <param name="pm">Monitor to publish progress to.</param>
	/// <exception cref="System.IO.IOException">an error occurred during connectivity checking.</exception>
	void CheckConnectivity(IConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, Set<ObjectId> haves, IProgressMonitor pm);

	/// <summary>
	/// POJO which is used to pass all information which is needed to perform
	/// connectivity check.
	/// </summary>
	public class ConnectivityCheckInfo {
		internal global::NGit.Repository repository;

		internal PackParser parser;

		internal bool checkObjects;

		internal List<ReceiveCommand> commands;

		internal RevWalk walk;

		/// <summary>Get database we write the stored objects into</summary>
		/// <value>database we write the stored objects into.</value>
		public virtual global::NGit.Repository Repository {
			get {
				return repository;
			}
			set {
				this.repository = value;
			}
		}

		/// <summary>Get the parser used to parse pack</summary>
		/// <value>the parser used to parse pack.</value>
		public virtual PackParser Parser {
			get {
				return parser;
			}
			set {
				this.parser = value;
			}
		}

		/// <summary>Whether checker should check objects</summary>
		/// <value>if checker should check objects.</value>
		public virtual bool CheckObjects {
			get {
				return checkObjects;
			}
			set {
				this.checkObjects = value;
			}
		}

		/// <summary>Get commands received by the current request</summary>
		/// <value>commands received by the current request.</value>
		public virtual List<ReceiveCommand> Commands {
			get {
				return commands;
			}
			set {
				this.commands = value;
			}
		}

		/// <summary>Get the walk to parse commits</summary>
		/// <value>the walk to parse commits</value>
		public virtual RevWalk Walk {
			get {
				return walk;
			}
			set {
				this.walk = value;
			}
		}
	}
}

public sealed class ConnectivityCheckerLambda(System.Action<IConnectivityChecker.ConnectivityCheckInfo, Set<ObjectId>, IProgressMonitor> body) : IConnectivityChecker {
	public void CheckConnectivity(IConnectivityChecker.ConnectivityCheckInfo a0, Set<ObjectId> a1, IProgressMonitor a2) {
		body(a0, a1, a2);
	}
}
