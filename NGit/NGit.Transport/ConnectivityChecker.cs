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
using ObjectId = NGit.ObjectId;
using ProgressMonitor = NGit.ProgressMonitor;
using Repository = NGit.Repository;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Checks that a received pack only depends on objects which are reachable from
 * a defined set of references.
 *
 * @since 5.7
 */
public interface ConnectivityChecker {
	/*
	 * Checks connectivity of the commit graph after pack uploading.
	 *
	 * @param connectivityCheckInfo
	 *            Input for the connectivity check.
	 * @param haves
	 *            Set of references known for client.
	 * @param pm
	 *            Monitor to publish progress to.
	 * @throws IOException
	 *             an error occurred during connectivity checking.
	 *
	 */
	void CheckConnectivity(ConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, Set<ObjectId> haves, ProgressMonitor pm);

	/*
	 * POJO which is used to pass all information which is needed to perform
	 * connectivity check.
	 */
	public class ConnectivityCheckInfo {
		internal Repository repository;

		internal PackParser parser;

		internal bool checkObjects;

		internal List<ReceiveCommand> commands;

		internal RevWalk walk;

		/*
		 * Get database we write the stored objects into
		 *
		 * @return database we write the stored objects into.
		 */
		public virtual Repository GetRepository() {
			return repository;
		}

		/*
		 * Set database we write the stored objects into
		 *
		 * @param repository
		 *            set database we write the stored objects into.
		 */
		public virtual void SetRepository(Repository repository) {
			this.repository = repository;
		}

		/*
		 * Get the parser used to parse pack
		 *
		 * @return the parser used to parse pack.
		 */
		public virtual PackParser GetParser() {
			return parser;
		}

		/*
		 * Set the parser
		 *
		 * @param parser
		 *            the parser to set
		 */
		public virtual void SetParser(PackParser parser) {
			this.parser = parser;
		}

		/*
		 * Whether checker should check objects
		 *
		 * @return if checker should check objects.
		 */
		public virtual bool IsCheckObjects() {
			return checkObjects;
		}

		/*
		 * Set whether objects should be checked
		 *
		 * @param checkObjects
		 *            set if checker should check referenced objects outside of
		 *            the received pack are reachable.
		 */
		public virtual void SetCheckObjects(bool checkObjects) {
			this.checkObjects = checkObjects;
		}

		/*
		 * Get commands received by the current request
		 *
		 * @return commands received by the current request.
		 */
		public virtual List<ReceiveCommand> GetCommands() {
			return commands;
		}

		/*
		 * Set commands received by the current request
		 *
		 * @param commands
		 *            commands received by the current request.
		 */
		public virtual void SetCommands(List<ReceiveCommand> commands) {
			this.commands = commands;
		}

		/*
		 * Set the walk to parse commits
		 *
		 * @param walk
		 *            the walk to parse commits
		 */
		public virtual void SetWalk(RevWalk walk) {
			this.walk = walk;
		}

		/*
		 * Get the walk to parse commits
		 *
		 * @return the walk to parse commits
		 */
		public virtual RevWalk GetWalk() {
			return walk;
		}
	}
}

public sealed class ConnectivityCheckerLambda(System.Action<ConnectivityChecker.ConnectivityCheckInfo, Set<ObjectId>, ProgressMonitor> body) : ConnectivityChecker {
	public void CheckConnectivity(ConnectivityChecker.ConnectivityCheckInfo a0, Set<ObjectId> a1, ProgressMonitor a2) {
		body(a0, a1, a2);
	}
}
