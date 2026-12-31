/*
 * Copyright (C) 2017, Two Sigma Open Source and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;

/*
 * The result of a submodule deinit command for a particular path
 *
 * @since 4.10
 */
public class SubmoduleDeinitResult {
	private string path;

	private SubmoduleDeinitCommand.SubmoduleDeinitStatus status;

	/*
	 * Constructor for SubmoduleDeinitResult
	 *
	 * @param path
	 *            path of the submodule
	 * @param status
	 *            effect of a SubmoduleDeinitCommand's execution
	 */
	public SubmoduleDeinitResult(string path, SubmoduleDeinitCommand.SubmoduleDeinitStatus status) {
		this.path = path;
		this.status = status;
	}

	/*
	 * Get the path of the submodule
	 *
	 * @return path of the submodule
	 */
	public virtual string Path {
		get {
			return path;
		}
		/*
		 * Set the path of the submodule
		 *
		 * @param path
		 *            path of the submodule
		 */
		set {
			this.path = value;
		}
	}

	/*
	 * Get the status of the command
	 *
	 * @return the status of the command
	 */
	public virtual SubmoduleDeinitCommand.SubmoduleDeinitStatus Status {
		get {
			return status;
		}
		/*
		 * Set the status of the command
		 *
		 * @param status
		 *            the status of the command
		 */
		set {
			this.status = value;
		}
	}
}
