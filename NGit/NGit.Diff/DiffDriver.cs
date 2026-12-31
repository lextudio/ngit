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
namespace NGit.Diff;

using Sharpen;

/// <summary>
/// Built-in drivers for various languages, sorted by name. These drivers will be
/// used to determine function names for a hunk.
/// </summary>
/// <remarks>
/// When writing or updating patterns, assume the contents are syntactically
/// correct. Patterns can be simple and need not cover all syntactical corner
/// cases, as long as they are sufficiently permissive.
/// </remarks>
public class DiffDriver : Sharpen.Enum {
	/// <summary>
	/// Built-in diff driver for <see href="https://learn.microsoft.com/en-us/cpp/cpp/cpp-language-reference">c++</see>
	/// </summary>
	public static readonly DiffDriver cpp = (DiffDriver)new DiffDriver(List.Of<string>("^[ \\t]*[A-Za-z_][A-Za-z_0-9]*:\\s*($|/[/*])"), List.Of<string>("^((::\\s*)?[A-Za-z_].*)$")).Init("cpp", 0);

	/// <summary>
	/// Built-in diff driver for <see href="https://devicetree-specification.readthedocs.io/en/stable/source-language.html">device
	/// tree files</see>
	/// </summary>
	public static readonly DiffDriver dts = (DiffDriver)new DiffDriver(List.Of<string>(";", "="), List.Of<string>("^[ \\t]*((/[ \\t]*\\{|&?[a-zA-Z_]).*)")).Init("dts", 1);

	/// <summary>
	/// Built-in diff driver for <see href="https://docs.oracle.com/javase/specs/jls/se21/html/index.html">java</see>
	/// </summary>
	public static readonly DiffDriver java = (DiffDriver)new DiffDriver(List.Of<string>("^[ \\t]*(catch|do|for|if|instanceof|new|return|switch|throw|while)"), List.Of<string>("^[ \\t]*(([a-z-]+[ \\t]+)*(class|enum|interface|record)[ \\t]+.*)$", "^[ \\t]*(([A-Za-z_<>&\\]\\[][?&<>.,A-Za-z_0-9]*[ \\t]+)+[A-Za-z_]" + "[A-Za-z_0-9]*[ \\t]*\\([^;]*)$")).Init("java", 2);

	/// <summary>
	/// Built-in diff driver for
	/// <see href="https://docs.python.org/3/reference/index.html">python</see>
	/// </summary>
	public static readonly DiffDriver python = (DiffDriver)new DiffDriver(List.Of<string>("^[ \\t]*((class|(async[ \\t]+)?def)[ \\t].*)$")).Init("python", 3);

	/// <summary>
	/// Built-in diff driver for
	/// <see href="https://doc.rust-lang.org/reference/introduction.html">rust</see>
	/// </summary>
	public static readonly DiffDriver rust = (DiffDriver)new DiffDriver(List.Of<string>("^[\\t ]*((pub(\\([^\\)]+\\))?[\\t ]+)?" + "((async|const|unsafe|extern([\\t ]+\"[^\"]+\"))[\\t ]+)?" + "(struct|enum|union|mod|trait|fn|impl|macro_rules!)[< \\t]+[^;]*)$")).Init("rust", 4);

	private static readonly DiffDriver[] values_ = { cpp, dts, java, python, rust };

	public static DiffDriver[] Values() {
		return (DiffDriver[])values_.Clone();
	}

	public static DiffDriver ValueOf(string name) {
		return (DiffDriver)Sharpen.Enum.ValueOf(typeof(DiffDriver), name);
	}

	private readonly List<Pattern> negatePatterns;

	private readonly List<Pattern> matchPatterns;

	internal DiffDriver(List<string> negate, List<string> match, int flags) {
		if (negate != null) {
			this.negatePatterns = negate.Stream().Map<Pattern>(new FunctionLambda<string, Pattern>((r) => Pattern.Compile(r, flags))).Collect<List<Pattern>, object>(Collectors.ToList<Pattern>());
		}
		else {
			this.negatePatterns = null;
		}
		this.matchPatterns = match.Stream().Map<Pattern>(new FunctionLambda<string, Pattern>((r) => Pattern.Compile(r, flags))).Collect<List<Pattern>, object>(Collectors.ToList<Pattern>());
	}

	internal DiffDriver(List<string> match) : this(null, match, 0) {
	}

	internal DiffDriver(List<string> negate, List<string> match) : this(negate, match, 0) {
	}

	/// <summary>
	/// Returns the list of patterns used to exclude certain lines from being
	/// considered as function names.
	/// </summary>
	/// <value>the list of negate patterns</value>
	public virtual List<Pattern> NegatePatterns => negatePatterns;

	/// <summary>
	/// Returns the list of patterns used to match lines for potential function
	/// names.
	/// </summary>
	/// <value>the list of match patterns</value>
	public virtual List<Pattern> MatchPatterns => matchPatterns;
}
