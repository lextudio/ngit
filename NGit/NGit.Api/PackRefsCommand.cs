/*
 * Copyright (c) 2024 Qualcomm Innovation Center, Inc.
 * and other copyright owners as documented in the project's IP log.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ProgressMonitor = NGit.ProgressMonitor;
using Repository = NGit.Repository;

/*
 * Optimize storage of references.
 *
 * @since 7.1
 */
public class PackRefsCommand : GitCommand<string> {
	private ProgressMonitor monitor;

	private bool all;

	/*
	 * Creates a new {@link PackRefsCommand} instance with default values.
	 *
	 * @param repo
	 * 		the repository this command will be used on
	 */
	public PackRefsCommand(Repository repo) : base(repo) {
		this.monitor = NullProgressMonitor.INSTANCE;
	}

	/*
	 * Set progress monitor
	 *
	 * @param monitor
	 * 		a progress monitor
	 * @return this instance
	 */
	public virtual PackRefsCommand SetProgressMonitor(ProgressMonitor monitor) {
		this.monitor = monitor;
		return this;
	}

	/*
	 * Specify whether to pack all the references.
	 *
	 * @param all
	 * 		if <code>true</code> all the loose refs will be packed
	 * @return this instance
	 */
	public virtual PackRefsCommand SetAll(bool all) {
		this.all = all;
		return this;
	}

	/*
	 * Whether to pack all the references
	 *
	 * @return whether to pack all the references
	 */
	public virtual bool IsAll() {
		return all;
	}

	public override string Call() {
		CheckCallable();
		try {
			repo.GetRefDatabase().PackRefs(monitor, this);
			return JGitText.Get().packRefsSuccessful;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().packRefsFailed, e);
		}
	}
}
