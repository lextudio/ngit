/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>A simple progress reporter printing on a stream.</summary>
public class TextProgressMonitor : BatchingProgressMonitor {
	private readonly Writer @out;

	private bool write;

	/// <summary>Initialize a new progress monitor.</summary>
	public TextProgressMonitor() : this(new PrintWriter(new OutputStreamWriter(JavaSystem.err, StandardCharsets.UTF_8))) {
	}

	/// <summary>Initialize a new progress monitor.</summary>
	/// <param name="out">the stream to receive messages on.</param>
	public TextProgressMonitor(Writer @out) {
		this.@out = @out;
		this.write = true;
	}

	protected internal override void OnUpdate(string taskName, int workCurr, Duration duration) {
		StringBuilder s = new StringBuilder();
		Format(s, taskName, workCurr, duration);
		Send(s);
	}

	protected internal override void OnEndTask(string taskName, int workCurr, Duration duration) {
		StringBuilder s = new StringBuilder();
		Format(s, taskName, workCurr, duration);
		s.Append("\n");
		//$NON-NLS-1$
		Send(s);
	}

	private void Format(StringBuilder s, string taskName, int workCurr, Duration duration) {
		s.Append("\r");
		//$NON-NLS-1$
		s.Append(taskName);
		s.Append(": ");
		//$NON-NLS-1$
		while (s.Length() < 25) {
			s.Append(' ');
		}
		s.Append(workCurr);
		AppendDuration(s, duration);
	}

	protected internal override void OnUpdate(string taskName, int cmp, int totalWork, int pcnt, Duration duration) {
		StringBuilder s = new StringBuilder();
		Format(s, taskName, cmp, totalWork, pcnt, duration);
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
		s.Append("\r");
		//$NON-NLS-1$
		s.Append(taskName);
		s.Append(": ");
		//$NON-NLS-1$
		while (s.Length() < 25) {
			s.Append(' ');
		}
		string endStr = Strings.ValueOf(totalWork);
		string curStr = Strings.ValueOf(cmp);
		while (curStr.Length < endStr.Length) {
			curStr = " " + curStr;
		}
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
		s.Append(curStr);
		s.Append('/');
		s.Append(endStr);
		s.Append(')');
		AppendDuration(s, duration);
	}

	private void Send(StringBuilder s) {
		if (write) {
			try {
				@out.Write(s.ToString());
				@out.Flush();
			}
			catch (System.IO.IOException err) {
				write = false;
			}
		}
	}
}
