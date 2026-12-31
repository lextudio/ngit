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

/// <summary>The result of a submodule deinit command for a particular path</summary>
public class SubmoduleDeinitResult {
	private string path;

	private SubmoduleDeinitCommand.SubmoduleDeinitStatus status;

	/// <summary>Constructor for SubmoduleDeinitResult</summary>
	/// <param name="path">path of the submodule</param>
	/// <param name="status">effect of a SubmoduleDeinitCommand's execution</param>
	public SubmoduleDeinitResult(string path, SubmoduleDeinitCommand.SubmoduleDeinitStatus status) {
		this.path = path;
		this.status = status;
	}

	/// <summary>Get the path of the submodule</summary>
	/// <value>path of the submodule</value>
	public virtual string Path {
		get {
			return path;
		}
		set {
			this.path = value;
		}
	}

	/// <summary>Get the status of the command</summary>
	/// <value>the status of the command</value>
	public virtual SubmoduleDeinitCommand.SubmoduleDeinitStatus Status {
		get {
			return status;
		}
		set {
			this.status = value;
		}
	}
}
