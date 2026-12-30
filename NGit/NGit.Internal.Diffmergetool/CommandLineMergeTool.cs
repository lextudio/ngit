/*
 * Copyright (C) 2018-2022, Andre Bossert <andre.bossert@siemens.com>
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
 * Pre-defined merge tools.
 *
 * Adds same merge tools as also pre-defined in C-Git see "git-core\mergetools\"
 * see links to command line parameter description for the tools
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
 * tortoisemerge
 * vimdiff
 * vimdiff2
 * vimdiff3
 * winmerge
 * xxdiff
 * </pre>
 *
 */
public class CommandLineMergeTool : Sharpen.Enum {
	/*
	 * See: <a href=
	 * "https://www.araxis.com/merge/documentation-windows/command-line.en">https://www.araxis.com/merge/documentation-windows/command-line.en</a>
	 */
	public static readonly CommandLineMergeTool araxis = (CommandLineMergeTool)new CommandLineMergeTool("compare", "-wait -merge -3 -a1 \"$BASE\" \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", "-wait -2 \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", false).Init("araxis", 0);

	/*
	 * See: <a href=
	 * "https://www.scootersoftware.com/v4help/index.html?command_line_reference.html">https://www.scootersoftware.com/v4help/index.html?command_line_reference.html</a>
	 */
	public static readonly CommandLineMergeTool bc = (CommandLineMergeTool)new CommandLineMergeTool("bcomp", "\"$LOCAL\" \"$REMOTE\" \"$BASE\" --mergeoutput=\"$MERGED\"", "\"$LOCAL\" \"$REMOTE\" --mergeoutput=\"$MERGED\"", false).Init("bc", 1);

	/*
	 * See: <a href=
	 * "https://www.scootersoftware.com/v4help/index.html?command_line_reference.html">https://www.scootersoftware.com/v4help/index.html?command_line_reference.html</a>
	 */
	public static readonly CommandLineMergeTool bc3 = (CommandLineMergeTool)new CommandLineMergeTool("bcompare", bc).Init("bc3", 2);

	/*
	 * See: <a href=
	 * "https://www.devart.com/codecompare/docs/index.html?merging_via_command_line.htm">https://www.devart.com/codecompare/docs/index.html?merging_via_command_line.htm</a>
	 */
	public static readonly CommandLineMergeTool codecompare = (CommandLineMergeTool)new CommandLineMergeTool("CodeMerge", "-MF=\"$LOCAL\" -TF=\"$REMOTE\" -BF=\"$BASE\" -RF=\"$MERGED\"", "-MF=\"$LOCAL\" -TF=\"$REMOTE\" -RF=\"$MERGED\"", false).Init("codecompare", 3);

	/*
	 * See: <a href=
	 * "https://www.deltawalker.com/integrate/command-line">https://www.deltawalker.com/integrate/command-line</a>
	 * <p>
	 * Hint: $(pwd) command must be defined
	 * </p>
	 */
	public static readonly CommandLineMergeTool deltawalker = (CommandLineMergeTool)new CommandLineMergeTool("DeltaWalker", "\"$LOCAL\" \"$REMOTE\" \"$BASE\" -pwd=\"$(pwd)\" -merged=\"$MERGED\"", "\"$LOCAL\" \"$REMOTE\" -pwd=\"$(pwd)\" -merged=\"$MERGED\"", true).Init("deltawalker", 4);

	/*
	 * See: <a href=
	 * "https://sourcegear.com/diffmerge/webhelp/sec__clargs__diff.html">https://sourcegear.com/diffmerge/webhelp/sec__clargs__diff.html</a>
	 */
	public static readonly CommandLineMergeTool diffmerge = (CommandLineMergeTool)new CommandLineMergeTool("diffmerge", "--merge --result=\"$MERGED\" \"$LOCAL\" \"$BASE\" \"$REMOTE\"", "--merge --result=\"$MERGED\" \"$LOCAL\" \"$REMOTE\"", true).Init("diffmerge", 5);

	/*
	 * See: <a href=
	 * "http://diffuse.sourceforge.net/manual.html#introduction-usage">http://diffuse.sourceforge.net/manual.html#introduction-usage</a>
	 * <p>
	 * Hint: check the ' | cat' for the call
	 * </p>
	 */
	public static readonly CommandLineMergeTool diffuse = (CommandLineMergeTool)new CommandLineMergeTool("diffuse", "\"$LOCAL\" \"$MERGED\" \"$REMOTE\" \"$BASE\"", "\"$LOCAL\" \"$MERGED\" \"$REMOTE\"", false).Init("diffuse", 6);

	/*
	 * See: <a href=
	 * "http://www.elliecomputing.com/en/OnlineDoc/ecmerge_en/44205167.asp">http://www.elliecomputing.com/en/OnlineDoc/ecmerge_en/44205167.asp</a>
	 */
	public static readonly CommandLineMergeTool ecmerge = (CommandLineMergeTool)new CommandLineMergeTool("ecmerge", "--default --mode=merge3 \"$BASE\" \"$LOCAL\" \"$REMOTE\" --to=\"$MERGED\"", "--default --mode=merge2 \"$LOCAL\" \"$REMOTE\" --to=\"$MERGED\"", false).Init("ecmerge", 7);

	/*
	 * See: <a href=
	 * "https://www.gnu.org/software/emacs/manual/html_node/emacs/Overview-of-Emerge.html">https://www.gnu.org/software/emacs/manual/html_node/emacs/Overview-of-Emerge.html</a>
	 * <p>
	 * Hint: $(basename) command must be defined
	 * </p>
	 */
	public static readonly CommandLineMergeTool emerge = (CommandLineMergeTool)new CommandLineMergeTool("emacs", "-f emerge-files-with-ancestor-command \"$LOCAL\" \"$REMOTE\" \"$BASE\" \"$(basename \"$MERGED\")\"", "-f emerge-files-command \"$LOCAL\" \"$REMOTE\" \"$(basename \"$MERGED\")\"", true).Init("emerge", 8);

	/*
	 * See: <a href=
	 * "https://www.prestosoft.com/ps.asp?page=htmlhelp/edp/command_line_options">https://www.prestosoft.com/ps.asp?page=htmlhelp/edp/command_line_options</a>
	 */
	public static readonly CommandLineMergeTool examdiff = (CommandLineMergeTool)new CommandLineMergeTool("ExamDiff", "-merge \"$LOCAL\" \"$BASE\" \"$REMOTE\" -o:\"$MERGED\" -nh", "-merge \"$LOCAL\" \"$REMOTE\" -o:\"$MERGED\" -nh", false).Init("examdiff", 9);

	/*
	 * See: <a href=
	 * "https://www.guiffy.com/help/GuiffyHelp/GuiffyCmd.html">https://www.guiffy.com/help/GuiffyHelp/GuiffyCmd.html</a>
	 */
	public static readonly CommandLineMergeTool guiffy = (CommandLineMergeTool)new CommandLineMergeTool("guiffy", "-s \"$LOCAL\" \"$REMOTE\" \"$BASE\" \"$MERGED\"", "-m \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", true).Init("guiffy", 10);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineMergeTool gvimdiff = (CommandLineMergeTool)new CommandLineMergeTool("gvim", "-f -d -c '4wincmd w | wincmd J' \"$LOCAL\" \"$BASE\" \"$REMOTE\" \"$MERGED\"", "-f -d -c 'wincmd l' \"$LOCAL\" \"$MERGED\" \"$REMOTE\"", true).Init("gvimdiff", 11);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineMergeTool gvimdiff2 = (CommandLineMergeTool)new CommandLineMergeTool("gvim", "-f -d -c 'wincmd l' \"$LOCAL\" \"$MERGED\" \"$REMOTE\"", "-f -d -c 'wincmd l' \"$LOCAL\" \"$MERGED\" \"$REMOTE\"", true).Init("gvimdiff2", 12);

	/*
	 * See: <a href= "http://vimdoc.sourceforge.net/htmldoc/diff.html"></a>
	 */
	public static readonly CommandLineMergeTool gvimdiff3 = (CommandLineMergeTool)new CommandLineMergeTool("gvim", "-f -d -c 'hid | hid | hid' \"$LOCAL\" \"$REMOTE\" \"$BASE\" \"$MERGED\"", "-f -d -c 'hid | hid' \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", true).Init("gvimdiff3", 13);

	/*
	 * See: <a href=
	 * "http://kdiff3.sourceforge.net/doc/documentation.html">http://kdiff3.sourceforge.net/doc/documentation.html</a>
	 */
	public static readonly CommandLineMergeTool kdiff3 = (CommandLineMergeTool)new CommandLineMergeTool("kdiff3", "--auto --L1 \"$MERGED (Base)\" --L2 \"$MERGED (Local)\" --L3 \"$MERGED (Remote)\" -o \"$MERGED\" \"$BASE\" \"$LOCAL\" \"$REMOTE\"", "--auto --L1 \"$MERGED (Local)\" --L2 \"$MERGED (Remote)\" -o \"$MERGED\" \"$LOCAL\" \"$REMOTE\"", true).Init("kdiff3", 14);

	/*
	 * See: <a href=
	 * "http://meldmerge.org/help/file-mode.html">http://meldmerge.org/help/file-mode.html</a>
	 * <p>
	 * Hint: use meld with output option only (new versions)
	 * </p>
	 */
	public static readonly CommandLineMergeTool meld = (CommandLineMergeTool)new CommandLineMergeTool("meld", "--output=\"$MERGED\" \"$LOCAL\" \"$BASE\" \"$REMOTE\"", "\"$LOCAL\" \"$MERGED\" \"$REMOTE\"", false).Init("meld", 15);

	/*
	 * See: <a href=
	 * "http://www.manpagez.com/man/1/opendiff/">http://www.manpagez.com/man/1/opendiff/</a>
	 * <p>
	 * Hint: check the ' | cat' for the call
	 * </p>
	 */
	public static readonly CommandLineMergeTool opendiff = (CommandLineMergeTool)new CommandLineMergeTool("opendiff", "\"$LOCAL\" \"$REMOTE\" -ancestor \"$BASE\" -merge \"$MERGED\"", "\"$LOCAL\" \"$REMOTE\" -merge \"$MERGED\"", false).Init("opendiff", 16);

	/*
	 * See: <a href=
	 * "https://www.perforce.com/manuals/v15.1/cmdref/p4_merge.html">https://www.perforce.com/manuals/v15.1/cmdref/p4_merge.html</a>
	 * <p>
	 * Hint: check how to fix "no base present" / create_virtual_base problem
	 * </p>
	 */
	public static readonly CommandLineMergeTool p4merge = (CommandLineMergeTool)new CommandLineMergeTool("p4merge", "\"$BASE\" \"$REMOTE\" \"$LOCAL\" \"$MERGED\"", "\"$REMOTE\" \"$LOCAL\" \"$MERGED\"", false).Init("p4merge", 17);

	/*
	 * See: <a href=
	 * "http://linux.math.tifr.res.in/manuals/man/tkdiff.html">http://linux.math.tifr.res.in/manuals/man/tkdiff.html</a>
	 */
	public static readonly CommandLineMergeTool tkdiff = (CommandLineMergeTool)new CommandLineMergeTool("tkdiff", "-a \"$BASE\" -o \"$MERGED\" \"$LOCAL\" \"$REMOTE\"", "-o \"$MERGED\" \"$LOCAL\" \"$REMOTE\"", true).Init("tkdiff", 18);

	/*
	 * See: <a href=
	 * "https://tortoisegit.org/docs/tortoisegitmerge/tme-automation.html#tme-automation-basics">https://tortoisegit.org/docs/tortoisegitmerge/tme-automation.html#tme-automation-basics</a>
	 * <p>
	 * Hint: merge without base is not supported
	 * </p>
	 * <p>
	 * Hint: cannot diff
	 * </p>
	 */
	public static readonly CommandLineMergeTool tortoisegitmerge = (CommandLineMergeTool)new CommandLineMergeTool("tortoisegitmerge", "-base \"$BASE\" -mine \"$LOCAL\" -theirs \"$REMOTE\" -merged \"$MERGED\"", null, false).Init("tortoisegitmerge", 19);

	/*
	 * See: <a href=
	 * "https://tortoisegit.org/docs/tortoisegitmerge/tme-automation.html#tme-automation-basics">https://tortoisegit.org/docs/tortoisegitmerge/tme-automation.html#tme-automation-basics</a>
	 * <p>
	 * Hint: merge without base is not supported
	 * </p>
	 * <p>
	 * Hint: cannot diff
	 * </p>
	 */
	public static readonly CommandLineMergeTool tortoisemerge = (CommandLineMergeTool)new CommandLineMergeTool("tortoisemerge", "-base:\"$BASE\" -mine:\"$LOCAL\" -theirs:\"$REMOTE\" -merged:\"$MERGED\"", null, false).Init("tortoisemerge", 20);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineMergeTool vimdiff = (CommandLineMergeTool)new CommandLineMergeTool("vim", gvimdiff).Init("vimdiff", 21);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineMergeTool vimdiff2 = (CommandLineMergeTool)new CommandLineMergeTool("vim", gvimdiff2).Init("vimdiff2", 22);

	/*
	 * See: <a href=
	 * "http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</a>
	 */
	public static readonly CommandLineMergeTool vimdiff3 = (CommandLineMergeTool)new CommandLineMergeTool("vim", gvimdiff3).Init("vimdiff3", 23);

	/*
	 * See: <a href=
	 * "http://manual.winmerge.org/Command_line.html">http://manual.winmerge.org/Command_line.html</a>
	 * <p>
	 * Hint: check how 'mergetool_find_win32_cmd "WinMergeU.exe" "WinMerge"'
	 * works
	 * </p>
	 */
	public static readonly CommandLineMergeTool winmerge = (CommandLineMergeTool)new CommandLineMergeTool("WinMergeU", "-u -e -dl Local -dr Remote \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", "-u -e -dl Local -dr Remote \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", false).Init("winmerge", 24);

	/*
	 * See: <a href=
	 * "http://furius.ca/xxdiff/doc/xxdiff-doc.html">http://furius.ca/xxdiff/doc/xxdiff-doc.html</a>
	 */
	public static readonly CommandLineMergeTool xxdiff = (CommandLineMergeTool)new CommandLineMergeTool("xxdiff", "-X --show-merged-pane -R 'Accel.SaveAsMerged: \"Ctrl+S\"' -R 'Accel.Search: \"Ctrl+F\"' -R 'Accel.SearchForward: \"Ctrl+G\"' --merged-file \"$MERGED\" \"$LOCAL\" \"$BASE\" \"$REMOTE\"", "-X -R 'Accel.SaveAsMerged: \"Ctrl+S\"' -R 'Accel.Search: \"Ctrl+F\"' -R 'Accel.SearchForward: \"Ctrl+G\"' --merged-file \"$MERGED\" \"$LOCAL\" \"$REMOTE\"", false).Init("xxdiff", 25);

	private static readonly CommandLineMergeTool[] values_ = { araxis, bc, bc3, codecompare, deltawalker, diffmerge, diffuse, ecmerge, emerge, examdiff, guiffy, gvimdiff, gvimdiff2, gvimdiff3, kdiff3, meld, opendiff, p4merge, tkdiff, tortoisegitmerge, tortoisemerge, vimdiff, vimdiff2, vimdiff3, winmerge, xxdiff };

	public static CommandLineMergeTool[] Values() {
		return (CommandLineMergeTool[])values_.Clone();
	}

	public static CommandLineMergeTool ValueOf(string name) {
		return (CommandLineMergeTool)Sharpen.Enum.ValueOf(typeof(CommandLineMergeTool), name);
	}

	internal CommandLineMergeTool(string path, string parametersWithBase, string parametersWithoutBase, bool exitCodeTrustable) {
		this.path = path;
		this.parametersWithBase = parametersWithBase;
		this.parametersWithoutBase = parametersWithoutBase;
		this.exitCodeTrustable = exitCodeTrustable;
	}

	internal CommandLineMergeTool(string path, CommandLineMergeTool from) : this(path, from.GetParameters(true), from.GetParameters(false), from.IsExitCodeTrustable()) {
	}

	private readonly string path;

	private readonly string parametersWithBase;

	private readonly string parametersWithoutBase;

	private readonly bool exitCodeTrustable;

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
	 * @param withBase
	 *            return parameters with base present?
	 * @return parameters with or without base present
	 */
	public virtual string GetParameters(bool withBase) {
		if (withBase) {
			return parametersWithBase;
		}
		return parametersWithoutBase;
	}

	/*
	 * Whether exit code can be trusted
	 *
	 * @return parameters
	 */
	public virtual bool IsExitCodeTrustable() {
		return exitCodeTrustable;
	}

	/*
	 * Whether command with with base present is valid
	 *
	 * @return true if command with base present is valid, false otherwise
	 */
	public virtual bool CanMergeWithoutBasePresent() {
		return parametersWithoutBase != null;
	}
}
