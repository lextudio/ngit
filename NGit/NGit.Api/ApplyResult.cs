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

/*
 * Encapsulates the result of a {@link org.eclipse.jgit.api.ApplyCommand}
 *
 * @since 2.0
 */
public class ApplyResult {
	private List<File> updatedFiles = new ArrayList<File>();

	/*
	 * Add updated file
	 *
	 * @param f
	 *            an updated file
	 * @return this instance
	 */
	public virtual ApplyResult AddUpdatedFile(File f) {
		updatedFiles.Add(f);
		return this;
	}

	/*
	 * Get updated files
	 *
	 * @return updated files
	 */
	public virtual List<File> GetUpdatedFiles() {
		return updatedFiles;
	}
}
