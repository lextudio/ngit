/*
 * Copyright (C) 2012, Sasa Zivkov <sasa.zivkov@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/*
 * A convenient base class which provides empty method bodies for all
 * ProgressMonitor methods.
 * <p>
 * Could be used in scenarios when only some of the progress notifications are
 * important and others can be ignored.
 */
public abstract class EmptyProgressMonitor : ProgressMonitor {
	public virtual void Start(int totalTasks) {
		// empty
	}

	public virtual void BeginTask(string title, int totalWork) {
		// empty
	}

	public virtual void Update(int completed) {
		// empty
	}

	public virtual void EndTask() {
		// empty
	}

	public virtual bool IsCancelled() {
		return false;
	}

	public virtual void ShowDuration(bool enabled) {
		// not implemented
	}
}
