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
using IProgressMonitor = NGit.IProgressMonitor;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;

/// <summary>Optimize storage of references.</summary>
public class PackRefsCommand : GitCommand<string> {
	private IProgressMonitor monitor;

	private bool all;

	/// <summary>Creates a new <see cref="PackRefsCommand"/> instance with default values.</summary>
	/// <param name="repo">the repository this command will be used on</param>
	public PackRefsCommand(global::NGit.Repository repo) : base(repo) {
		this.monitor = NullProgressMonitor.Instance;
	}

	/// <summary>Set progress monitor</summary>
	/// <param name="monitor">a progress monitor</param>
	/// <returns>this instance</returns>
	public virtual PackRefsCommand SetProgressMonitor(IProgressMonitor monitor) {
		this.monitor = monitor;
		return this;
	}

	/// <summary>Specify whether to pack all the references.</summary>
	/// <param name="all">if <c>true</c> all the loose refs will be packed</param>
	/// <returns>this instance</returns>
	public virtual PackRefsCommand SetAll(bool all) {
		this.all = all;
		return this;
	}

	/// <summary>Whether to pack all the references</summary>
	/// <value>whether to pack all the references</value>
	public virtual bool IsAll => all;

	public override string Call() {
		CheckCallable();
		try {
			repo.RefDatabase.PackRefs(monitor, this);
			return JGitText.Get().packRefsSuccessful;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().packRefsFailed, e);
		}
	}
}
