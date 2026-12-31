/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using CommandFailedException = NGit.Errors.CommandFailedException;
using Repository = NGit.Repository;

/// <summary>FS implementation for Cygwin on Windows</summary>
public class FS_Win32_Cygwin : FS_Win32 {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(FS_Win32_Cygwin));

	private static string cygpath;

	/// <summary>Whether cygwin is found</summary>
	/// <returns>true if cygwin is found</returns>
	public static bool IsCygwin() {
		string path = JavaSystem.GetProperty("java.library.path");
		//$NON-NLS-1$
		if (path == null) {
			return false;
		}
		File found = FS.SearchPath(path, "cygpath.exe");
		//$NON-NLS-1$
		if (found != null) {
			cygpath = found.GetPath();
		}
		return cygpath != null;
	}

	/// <summary>Constructor</summary>
	public FS_Win32_Cygwin() {
	}

	/// <summary>Constructor</summary>
	/// <param name="src">instance whose attributes to copy</param>
	protected internal FS_Win32_Cygwin(FS src) : base(src) {
	}

	public override FS NewInstance() {
		return new FS_Win32_Cygwin(this);
	}

	public override File Resolve(File dir, string pn) {
		string useCygPath = JavaSystem.GetProperty("jgit.usecygpath");
		//$NON-NLS-1$
		if (useCygPath != null && useCygPath.Equals("true")) {
			//$NON-NLS-1$
			string w;
			try {
				w = FS.ReadPipe(dir, new string[] { cygpath, "--windows", "--absolute", pn }, StandardCharsets.UTF_8.Name());
			}
			catch (CommandFailedException e) {
				LOG.Warn(e.Message);
				return null;
			}
			if (!StringUtils.IsEmptyOrNull(w)) {
				return new File(w);
			}
		}
		return base.Resolve(dir, pn);
	}

	protected internal override File UserHomeImpl() {
		string home = JavaSystem.Getenv("HOME");
		//$NON-NLS-1$
		if (home == null || home.Length == 0) {
			return base.UserHomeImpl();
		}
		return Resolve(new File("."), home);
		//$NON-NLS-1$
	}

	public override ProcessBuilder RunInShell(string cmd, string[] args) {
		global::Sharpen.List<string> argv = new ArrayList<string>(4 + args.Length);
		argv.Add("sh.exe");
		//$NON-NLS-1$
		argv.Add("-c");
		//$NON-NLS-1$
		argv.Add(cmd + " \"$@\"");
		//$NON-NLS-1$
		argv.Add(cmd);
		argv.AddAll(Arrays.AsList<string>(args));
		ProcessBuilder proc = new ProcessBuilder();
		proc.Command(argv);
		return proc;
	}

	internal override string ShellQuote(string cmd) {
		return QuotedString.Bourne.Quote(cmd.Replace(File.separatorChar, '/'));
	}

	public override string Relativize(string @base, string other) {
		string relativized = base.Relativize(@base, other);
		return relativized.Replace(File.separatorChar, '/');
	}

	public override ProcessResult RunHookIfPresent(Repository repository, string hookName, string[] args, OutputStream outRedirect, OutputStream errRedirect, string stdinArgs) {
		return InternalRunHookIfPresent(repository, hookName, args, outRedirect, errRedirect, stdinArgs);
	}
}
