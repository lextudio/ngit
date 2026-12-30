/*
 * Copyright (C) 2018-2021, Andre Bossert <andre.bossert@siemens.com>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Diffmergetool;

using Sharpen;

/*
 * Pre-defined command line diff tools.
 *
 * Adds same diff tools as also pre-defined in C-Git
 * <p>
 * see "git-core\mergetools\"
 * </p>
 * <p>
 * see links to command line parameter description for the tools
 * </p>
 *
 * <pre>
 * araxis
 * bc
 * bc3
 * codecompare
 * deltawalker
 * diffmerge
 * diffuse
 * ecmerge
 * emerge
 * examdiff
 * guiffy
 * gvimdiff
 * gvimdiff2
 * gvimdiff3
 * kdiff3
 * kompare
 * meld
 * opendiff
 * p4merge
 * tkdiff
 * vimdiff
 * vimdiff2
 * vimdiff3
 * winmerge
 * xxdiff
 * </pre>
 *
 */
public class CommandLineDiffTool : Sharpen.Enum {
	/*
	 * See: <a href=
	 * "https://www.araxis.com/merge/documentation-windows/command-line.en">https://www.araxis.com/merge/documentation-windows/command-line.en</a>
	 */
	public static readonly CommandLineDiffTool araxis = (CommandLineDiffTool)new CommandLineDiffTool("compare", "-wait -2 \"$LOCAL\" \"$REMOTE\"").Init("araxis", 0);

	/*
	 * See: <a href=
	 * "https://www.scootersoftware.com/v4help/index.html?command_line_reference.html">https://www.scootersoftware.com/v4help/index.html?command_line_reference.html</a>
	 */
	public static readonly CommandLineDiffTool bc = (CommandLineDiffTool)new CommandLineDiffTool("bcomp", "\"$LOCAL\" \"$REMOTE\"").Init("bc", 1);

	/*
	 * See: <a href=
	 * "https://www.scootersoftware.com/v4help/index.html?command_line_reference.html">https://www.scootersoftware.com/v4help/index.html?command_line_reference.html</a>
	 */
	public static readonly CommandLineDiffTool bc3 = (CommandLineDiffTool)new CommandLineDiffTool("bcompare", bc).Init("bc3", 2);

	/*
	 * See: <a href=
	 * "https://www.devart.com/codecompare/docs/index.html?comparing_via_command_line.htm">https://www.devart.com/codecompare/docs/index.html?comparing_via_command_line.htm</a>
	 */
	public static readonly CommandLineDiffTool codecompare = (CommandLineDiffTool)new CommandLineDiffTool("CodeCompare", "\"$LOCAL\" \"$REMOTE\"").Init("codecompare", 3);

	/*
	 * See: <a href=
	 * "https://www.deltawalker.com/integrate/command-line">https://www.deltawalker.com/integrate/command-line</a>
	 */
	public static readonly CommandLineDiffTool deltawalker = (CommandLineDiffTool)new CommandLineDiffTool("DeltaWalker", "\"$LOCAL\" \"$REMOTE\"").Init("deltawalker", 4);

	/*
	 * See: <a href=
	 * "https://sourcegear.com/diffmerge/webhelp/sec__clargs__diff.html">https://sourcegear.com/diffmerge/webhelp/sec__clargs__diff.html</a>
	 */
	public static readonly CommandLineDiffTool diffmerge = (CommandLineDiffTool)new CommandLineDiffTool("diffmerge", "\"$LOCAL\" \"$REMOTE\"").Init("diffmerge", 5);

	/*
	 * See: <a href=
	 * "http://diffuse.sourceforge.net/manual.html#introduction-usage">http://diffuse.sourceforge.net/manual.html#introduction-usage</a>
	 */
	public static readonly CommandLineDiffTool diffuse = (CommandLineDiffTool)new CommandLineDiffTool("diffuse", "\"$LOCAL\" \"$REMOTE\"").Init("diffuse", 6);

	/*
	 * See: <a href=
	 * "http://www.elliecomputing.com/en/OnlineDoc/ecmerge_en/44205167.asp">http://www.elliecomputing.com/en/OnlineDoc/ecmerge_en/44205167.asp</a>
	 */
	public static readonly CommandLineDiffTool ecmerge = (CommandLineDiffTool)new CommandLineDiffTool("ecmerge", "--default --mode=diff2 \"$LOCAL\" \"$REMOTE\"").Init("ecmerge", 7);

	/*
	 * See: <a href=
	 * "https://www.gnu.org/software/emacs/manual/html_node/emacs/Overview-of-Emerge.html">https://www.gnu.org/software/emacs/manual/html_node/emacs/Overview-of-Emerge.html</a>
	 */
	public static readonly CommandLineDiffTool emerge = (CommandLineDiffTool)new CommandLineDiffTool("emacs", "-f emerge-files-command \"$LOCAL\" \"$REMOTE\"").Init("emerge", 8);

	/*
	 * See: <a href=
	 * "https://www.prestosoft.com/ps.asp?page=htmlhelp/edp/command_line_options">https://www.prestosoft.com/ps.asp?page=htmlhelp/edp/command_line_options</a>
	 */
	public static readonly CommandLineDiffTool examdiff = (CommandLineDiffTool)new CommandLineDiffTool("ExamDiff", "\"$LOCAL\" \"$REMOTE\" -nh").Init("examdiff", 9);

	/*
	 * See: <a href=
	 * "https://www.guiffy.com/help/GuiffyHelp/GuiffyCmd.html">https://www.guiffy.com/help/GuiffyHelp/GuiffyCmd.html</a>
	 */
	public static readonly CommandLineDiffTool guiffy = (CommandLineDiffTool)new CommandLineDiffTool("guiffy", "\"$LOCAL\" \"$REMOTE\"").Init("guiffy", 10);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineDiffTool gvimdiff = (CommandLineDiffTool)new CommandLineDiffTool("gvimdiff", "\"$LOCAL\" \"$REMOTE\"").Init("gvimdiff", 11);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineDiffTool gvimdiff2 = (CommandLineDiffTool)new CommandLineDiffTool(gvimdiff).Init("gvimdiff2", 12);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineDiffTool gvimdiff3 = (CommandLineDiffTool)new CommandLineDiffTool(gvimdiff).Init("gvimdiff3", 13);

	/*
	 * See: <a href=
	 * "http://kdiff3.sourceforge.net/doc/documentation.html">http://kdiff3.sourceforge.net/doc/documentation.html</a>
	 */
	public static readonly CommandLineDiffTool kdiff3 = (CommandLineDiffTool)new CommandLineDiffTool("kdiff3", "--L1 \"$MERGED (A)\" --L2 \"$MERGED (B)\" \"$LOCAL\" \"$REMOTE\"").Init("kdiff3", 14);

	/*
	 * See: <a href=
	 * "https://docs.kde.org/trunk5/en/kdesdk/kompare/commandline-options.html">https://docs.kde.org/trunk5/en/kdesdk/kompare/commandline-options.html</a>
	 */
	public static readonly CommandLineDiffTool kompare = (CommandLineDiffTool)new CommandLineDiffTool("kompare", "\"$LOCAL\" \"$REMOTE\"").Init("kompare", 15);

	/*
	 * See: <a href=
	 * "ttp://meldmerge.org/help/file-mode.html">http://meldmerge.org/help/file-mode.html</a>
	 */
	public static readonly CommandLineDiffTool meld = (CommandLineDiffTool)new CommandLineDiffTool("meld", "\"$LOCAL\" \"$REMOTE\"").Init("meld", 16);

	/*
	 * See: <a href=
	 * "http://www.manpagez.com/man/1/opendiff/">http://www.manpagez.com/man/1/opendiff/</a>
	 * <p>
	 * Hint: check the ' | cat' for the call
	 * </p>
	 */
	public static readonly CommandLineDiffTool opendiff = (CommandLineDiffTool)new CommandLineDiffTool("opendiff", "\"$LOCAL\" \"$REMOTE\"").Init("opendiff", 17);

	/*
	 * See: <a href=
	 * "https://www.perforce.com/manuals/v15.1/cmdref/p4_merge.html">https://www.perforce.com/manuals/v15.1/cmdref/p4_merge.html</a>
	 */
	public static readonly CommandLineDiffTool p4merge = (CommandLineDiffTool)new CommandLineDiffTool("p4merge", "\"$LOCAL\" \"$REMOTE\"").Init("p4merge", 18);

	/*
	 * See: <a href=
	 * "http://linux.math.tifr.res.in/manuals/man/tkdiff.html">http://linux.math.tifr.res.in/manuals/man/tkdiff.html</a>
	 */
	public static readonly CommandLineDiffTool tkdiff = (CommandLineDiffTool)new CommandLineDiffTool("tkdiff", "\"$LOCAL\" \"$REMOTE\"").Init("tkdiff", 19);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineDiffTool vimdiff = (CommandLineDiffTool)new CommandLineDiffTool("vimdiff", gvimdiff).Init("vimdiff", 20);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineDiffTool vimdiff2 = (CommandLineDiffTool)new CommandLineDiffTool(vimdiff).Init("vimdiff2", 21);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineDiffTool vimdiff3 = (CommandLineDiffTool)new CommandLineDiffTool(vimdiff).Init("vimdiff3", 22);

	/*
	 * See: <a href=
	 * "http://manual.winmerge.org/Command_line.html">http://manual.winmerge.org/Command_line.html</a>
	 * <p>
	 * Hint: check how 'mergetool_find_win32_cmd "WinMergeU.exe" "WinMerge"'
	 * works
	 * </p>
	 */
	public static readonly CommandLineDiffTool winmerge = (CommandLineDiffTool)new CommandLineDiffTool("WinMergeU", "-u -e \"$LOCAL\" \"$REMOTE\"").Init("winmerge", 23);

	/*
	 * See: <a href=
	 * "http://furius.ca/xxdiff/doc/xxdiff-doc.html">http://furius.ca/xxdiff/doc/xxdiff-doc.html</a>
	 */
	public static readonly CommandLineDiffTool xxdiff = (CommandLineDiffTool)new CommandLineDiffTool("xxdiff", "-R 'Accel.Search: \"Ctrl+F\"' -R 'Accel.SearchForward: \"Ctrl+G\"' \"$LOCAL\" \"$REMOTE\"").Init("xxdiff", 24);

	private static readonly CommandLineDiffTool[] values_ = { araxis, bc, bc3, codecompare, deltawalker, diffmerge, diffuse, ecmerge, emerge, examdiff, guiffy, gvimdiff, gvimdiff2, gvimdiff3, kdiff3, kompare, meld, opendiff, p4merge, tkdiff, vimdiff, vimdiff2, vimdiff3, winmerge, xxdiff };

	public static CommandLineDiffTool[] Values() {
		return (CommandLineDiffTool[])values_.Clone();
	}

	public static CommandLineDiffTool ValueOf(string name) {
		return (CommandLineDiffTool)Sharpen.Enum.ValueOf(typeof(CommandLineDiffTool), name);
	}

	internal CommandLineDiffTool(string path, string parameters) {
		this.path = path;
		this.parameters = parameters;
	}

	internal CommandLineDiffTool(CommandLineDiffTool from) : this(from.GetPath(), from.GetParameters()) {
	}

	internal CommandLineDiffTool(string path, CommandLineDiffTool from) : this(path, from.GetParameters()) {
	}

	private readonly string path;

	private readonly string parameters;

	/*
	 * Get path
	 *
	 * @return path
	 */
	public virtual string GetPath() {
		return path;
	}

	/*
	 * Get parameters
	 *
	 * @return parameters as one string
	 */
	public virtual string GetParameters() {
		return parameters;
	}
}
