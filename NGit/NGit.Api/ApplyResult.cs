/*
 * Copyright (C) 2011, 2012 IBM Corporation and others. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;

/// <summary>Encapsulates the result of a <see cref="ApplyCommand"/></summary>
public class ApplyResult {
	private List<File> updatedFiles = new ArrayList<File>();

	/// <summary>Add updated file</summary>
	/// <param name="f">an updated file</param>
	/// <returns>this instance</returns>
	public virtual ApplyResult AddUpdatedFile(File f) {
		updatedFiles.Add(f);
		return this;
	}

	/// <summary>Get updated files</summary>
	/// <value>updated files</value>
	public virtual List<File> UpdatedFiles => updatedFiles;
}
