/*
 * Copyright (C) 2008-2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using BatchingProgressMonitor = NGit.BatchingProgressMonitor;
using Constants = NGit.Constants;

/// <summary>Write progress messages out to the sideband channel.</summary>
internal class SideBandProgressMonitor : BatchingProgressMonitor {
	private readonly OutputStream @out;

	private bool write;

	internal SideBandProgressMonitor(OutputStream os) {
		@out = os;
		write = true;
	}

	protected internal override void OnUpdate(string taskName, int workCurr, Duration duration) {
		StringBuilder s = new StringBuilder();
		Format(s, taskName, workCurr, duration);
		s.Append("   \r");
		//$NON-NLS-1$
		Send(s);
	}

	protected internal override void OnEndTask(string taskName, int workCurr, Duration duration) {
		StringBuilder s = new StringBuilder();
		Format(s, taskName, workCurr, duration);
		s.Append(", done\n");
		//$NON-NLS-1$
		Send(s);
	}

	private void Format(StringBuilder s, string taskName, int workCurr, Duration duration) {
		s.Append(taskName);
		s.Append(": ");
		//$NON-NLS-1$
		s.Append(workCurr);
		AppendDuration(s, duration);
	}

	protected internal override void OnUpdate(string taskName, int cmp, int totalWork, int pcnt, Duration duration) {
		StringBuilder s = new StringBuilder();
		Format(s, taskName, cmp, totalWork, pcnt, duration);
		s.Append("   \r");
		//$NON-NLS-1$
		Send(s);
	}

	protected internal override void OnEndTask(string taskName, int cmp, int totalWork, int pcnt, Duration duration) {
		StringBuilder s = new StringBuilder();
		Format(s, taskName, cmp, totalWork, pcnt, duration);
		s.Append("\n");
		//$NON-NLS-1$
		Send(s);
	}

	private void Format(StringBuilder s, string taskName, int cmp, int totalWork, int pcnt, Duration duration) {
		s.Append(taskName);
		s.Append(": ");
		//$NON-NLS-1$
		if (pcnt < 100) {
			s.Append(' ');
		}
		if (pcnt < 10) {
			s.Append(' ');
		}
		s.Append(pcnt);
		s.Append("% (");
		//$NON-NLS-1$
		s.Append(cmp);
		s.Append('/');
		s.Append(totalWork);
		s.Append(')');
		AppendDuration(s, duration);
	}

	private void Send(StringBuilder s) {
		if (write) {
			try {
				@out.Write(Constants.Encode(s.ToString()));
				@out.Flush();
			}
			catch (System.IO.IOException err) {
				write = false;
			}
		}
	}
}
