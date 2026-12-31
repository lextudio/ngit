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

/// <summary>
/// Pre-defined merge tools.
///
/// Adds same merge tools as also pre-defined in C-Git see "git-core\mergetools\"
/// see links to command line parameter description for the tools
/// </summary>
/// <remarks>
/// <code>
/// araxis
/// bc
/// bc3
/// codecompare
/// deltawalker
/// diffmerge
/// diffuse
/// ecmerge
/// emerge
/// examdiff
/// guiffy
/// gvimdiff
/// gvimdiff2
/// gvimdiff3
/// kdiff3
/// kompare
/// meld
/// opendiff
/// p4merge
/// tkdiff
/// tortoisemerge
/// vimdiff
/// vimdiff2
/// vimdiff3
/// winmerge
/// xxdiff
/// </code>
/// </remarks>
public class CommandLineMergeTool : Sharpen.Enum {
	/// <summary>
	/// See: <see href="https://www.araxis.com/merge/documentation-windows/command-line.en">https://www.araxis.com/merge/documentation-windows/command-line.en</see>
	/// </summary>
	public static readonly CommandLineMergeTool araxis = (CommandLineMergeTool)new CommandLineMergeTool("compare", "-wait -merge -3 -a1 \"$BASE\" \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", "-wait -2 \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", false).Init("araxis", 0);

	/// <summary>
	/// See: <see href="https://www.scootersoftware.com/v4help/index.html?command_line_reference.html">https://www.scootersoftware.com/v4help/index.html?command_line_reference.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool bc = (CommandLineMergeTool)new CommandLineMergeTool("bcomp", "\"$LOCAL\" \"$REMOTE\" \"$BASE\" --mergeoutput=\"$MERGED\"", "\"$LOCAL\" \"$REMOTE\" --mergeoutput=\"$MERGED\"", false).Init("bc", 1);

	/// <summary>
	/// See: <see href="https://www.scootersoftware.com/v4help/index.html?command_line_reference.html">https://www.scootersoftware.com/v4help/index.html?command_line_reference.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool bc3 = (CommandLineMergeTool)new CommandLineMergeTool("bcompare", bc).Init("bc3", 2);

	/// <summary>
	/// See: <see href="https://www.devart.com/codecompare/docs/index.html?merging_via_command_line.htm">https://www.devart.com/codecompare/docs/index.html?merging_via_command_line.htm</see>
	/// </summary>
	public static readonly CommandLineMergeTool codecompare = (CommandLineMergeTool)new CommandLineMergeTool("CodeMerge", "-MF=\"$LOCAL\" -TF=\"$REMOTE\" -BF=\"$BASE\" -RF=\"$MERGED\"", "-MF=\"$LOCAL\" -TF=\"$REMOTE\" -RF=\"$MERGED\"", false).Init("codecompare", 3);

	/// <summary>
	/// See: <see href="https://www.deltawalker.com/integrate/command-line">https://www.deltawalker.com/integrate/command-line</see>
	/// </summary>
	/// <remarks>Hint: $(pwd) command must be defined</remarks>
	public static readonly CommandLineMergeTool deltawalker = (CommandLineMergeTool)new CommandLineMergeTool("DeltaWalker", "\"$LOCAL\" \"$REMOTE\" \"$BASE\" -pwd=\"$(pwd)\" -merged=\"$MERGED\"", "\"$LOCAL\" \"$REMOTE\" -pwd=\"$(pwd)\" -merged=\"$MERGED\"", true).Init("deltawalker", 4);

	/// <summary>
	/// See: <see href="https://sourcegear.com/diffmerge/webhelp/sec__clargs__diff.html">https://sourcegear.com/diffmerge/webhelp/sec__clargs__diff.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool diffmerge = (CommandLineMergeTool)new CommandLineMergeTool("diffmerge", "--merge --result=\"$MERGED\" \"$LOCAL\" \"$BASE\" \"$REMOTE\"", "--merge --result=\"$MERGED\" \"$LOCAL\" \"$REMOTE\"", true).Init("diffmerge", 5);

	/// <summary>
	/// See: <see href="http://diffuse.sourceforge.net/manual.html#introduction-usage">http://diffuse.sourceforge.net/manual.html#introduction-usage</see>
	/// </summary>
	/// <remarks>Hint: check the ' | cat' for the call</remarks>
	public static readonly CommandLineMergeTool diffuse = (CommandLineMergeTool)new CommandLineMergeTool("diffuse", "\"$LOCAL\" \"$MERGED\" \"$REMOTE\" \"$BASE\"", "\"$LOCAL\" \"$MERGED\" \"$REMOTE\"", false).Init("diffuse", 6);

	/// <summary>
	/// See: <see href="http://www.elliecomputing.com/en/OnlineDoc/ecmerge_en/44205167.asp">http://www.elliecomputing.com/en/OnlineDoc/ecmerge_en/44205167.asp</see>
	/// </summary>
	public static readonly CommandLineMergeTool ecmerge = (CommandLineMergeTool)new CommandLineMergeTool("ecmerge", "--default --mode=merge3 \"$BASE\" \"$LOCAL\" \"$REMOTE\" --to=\"$MERGED\"", "--default --mode=merge2 \"$LOCAL\" \"$REMOTE\" --to=\"$MERGED\"", false).Init("ecmerge", 7);

	/// <summary>
	/// See: <see href="https://www.gnu.org/software/emacs/manual/html_node/emacs/Overview-of-Emerge.html">https://www.gnu.org/software/emacs/manual/html_node/emacs/Overview-of-Emerge.html</see>
	/// </summary>
	/// <remarks>Hint: $(basename) command must be defined</remarks>
	public static readonly CommandLineMergeTool emerge = (CommandLineMergeTool)new CommandLineMergeTool("emacs", "-f emerge-files-with-ancestor-command \"$LOCAL\" \"$REMOTE\" \"$BASE\" \"$(basename \"$MERGED\")\"", "-f emerge-files-command \"$LOCAL\" \"$REMOTE\" \"$(basename \"$MERGED\")\"", true).Init("emerge", 8);

	/// <summary>
	/// See: <see href="https://www.prestosoft.com/ps.asp?page=htmlhelp/edp/command_line_options">https://www.prestosoft.com/ps.asp?page=htmlhelp/edp/command_line_options</see>
	/// </summary>
	public static readonly CommandLineMergeTool examdiff = (CommandLineMergeTool)new CommandLineMergeTool("ExamDiff", "-merge \"$LOCAL\" \"$BASE\" \"$REMOTE\" -o:\"$MERGED\" -nh", "-merge \"$LOCAL\" \"$REMOTE\" -o:\"$MERGED\" -nh", false).Init("examdiff", 9);

	/// <summary>
	/// See: <see href="https://www.guiffy.com/help/GuiffyHelp/GuiffyCmd.html">https://www.guiffy.com/help/GuiffyHelp/GuiffyCmd.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool guiffy = (CommandLineMergeTool)new CommandLineMergeTool("guiffy", "-s \"$LOCAL\" \"$REMOTE\" \"$BASE\" \"$MERGED\"", "-m \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", true).Init("guiffy", 10);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool gvimdiff = (CommandLineMergeTool)new CommandLineMergeTool("gvim", "-f -d -c '4wincmd w | wincmd J' \"$LOCAL\" \"$BASE\" \"$REMOTE\" \"$MERGED\"", "-f -d -c 'wincmd l' \"$LOCAL\" \"$MERGED\" \"$REMOTE\"", true).Init("gvimdiff", 11);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool gvimdiff2 = (CommandLineMergeTool)new CommandLineMergeTool("gvim", "-f -d -c 'wincmd l' \"$LOCAL\" \"$MERGED\" \"$REMOTE\"", "-f -d -c 'wincmd l' \"$LOCAL\" \"$MERGED\" \"$REMOTE\"", true).Init("gvimdiff2", 12);

	/// <summary>See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html"></see></summary>
	public static readonly CommandLineMergeTool gvimdiff3 = (CommandLineMergeTool)new CommandLineMergeTool("gvim", "-f -d -c 'hid | hid | hid' \"$LOCAL\" \"$REMOTE\" \"$BASE\" \"$MERGED\"", "-f -d -c 'hid | hid' \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", true).Init("gvimdiff3", 13);

	/// <summary>
	/// See: <see href="http://kdiff3.sourceforge.net/doc/documentation.html">http://kdiff3.sourceforge.net/doc/documentation.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool kdiff3 = (CommandLineMergeTool)new CommandLineMergeTool("kdiff3", "--auto --L1 \"$MERGED (Base)\" --L2 \"$MERGED (Local)\" --L3 \"$MERGED (Remote)\" -o \"$MERGED\" \"$BASE\" \"$LOCAL\" \"$REMOTE\"", "--auto --L1 \"$MERGED (Local)\" --L2 \"$MERGED (Remote)\" -o \"$MERGED\" \"$LOCAL\" \"$REMOTE\"", true).Init("kdiff3", 14);

	/// <summary>
	/// See: <see href="http://meldmerge.org/help/file-mode.html">http://meldmerge.org/help/file-mode.html</see>
	/// </summary>
	/// <remarks>Hint: use meld with output option only (new versions)</remarks>
	public static readonly CommandLineMergeTool meld = (CommandLineMergeTool)new CommandLineMergeTool("meld", "--output=\"$MERGED\" \"$LOCAL\" \"$BASE\" \"$REMOTE\"", "\"$LOCAL\" \"$MERGED\" \"$REMOTE\"", false).Init("meld", 15);

	/// <summary>
	/// See: <see href="http://www.manpagez.com/man/1/opendiff/">http://www.manpagez.com/man/1/opendiff/</see>
	/// </summary>
	/// <remarks>Hint: check the ' | cat' for the call</remarks>
	public static readonly CommandLineMergeTool opendiff = (CommandLineMergeTool)new CommandLineMergeTool("opendiff", "\"$LOCAL\" \"$REMOTE\" -ancestor \"$BASE\" -merge \"$MERGED\"", "\"$LOCAL\" \"$REMOTE\" -merge \"$MERGED\"", false).Init("opendiff", 16);

	/// <summary>
	/// See: <see href="https://www.perforce.com/manuals/v15.1/cmdref/p4_merge.html">https://www.perforce.com/manuals/v15.1/cmdref/p4_merge.html</see>
	/// </summary>
	/// <remarks>Hint: check how to fix "no base present" / create_virtual_base problem</remarks>
	public static readonly CommandLineMergeTool p4merge = (CommandLineMergeTool)new CommandLineMergeTool("p4merge", "\"$BASE\" \"$REMOTE\" \"$LOCAL\" \"$MERGED\"", "\"$REMOTE\" \"$LOCAL\" \"$MERGED\"", false).Init("p4merge", 17);

	/// <summary>
	/// See: <see href="http://linux.math.tifr.res.in/manuals/man/tkdiff.html">http://linux.math.tifr.res.in/manuals/man/tkdiff.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool tkdiff = (CommandLineMergeTool)new CommandLineMergeTool("tkdiff", "-a \"$BASE\" -o \"$MERGED\" \"$LOCAL\" \"$REMOTE\"", "-o \"$MERGED\" \"$LOCAL\" \"$REMOTE\"", true).Init("tkdiff", 18);

	/// <summary>
	/// See: <see href="https://tortoisegit.org/docs/tortoisegitmerge/tme-automation.html#tme-automation-basics">https://tortoisegit.org/docs/tortoisegitmerge/tme-automation.html#tme-automation-basics</see>
	/// </summary>
	/// <remarks>
	/// <para>
	/// Hint: merge without base is not supported
	/// </para>
	/// <para>
	/// Hint: cannot diff
	/// </para>
	/// </remarks>
	public static readonly CommandLineMergeTool tortoisegitmerge = (CommandLineMergeTool)new CommandLineMergeTool("tortoisegitmerge", "-base \"$BASE\" -mine \"$LOCAL\" -theirs \"$REMOTE\" -merged \"$MERGED\"", null, false).Init("tortoisegitmerge", 19);

	/// <summary>
	/// See: <see href="https://tortoisegit.org/docs/tortoisegitmerge/tme-automation.html#tme-automation-basics">https://tortoisegit.org/docs/tortoisegitmerge/tme-automation.html#tme-automation-basics</see>
	/// </summary>
	/// <remarks>
	/// <para>
	/// Hint: merge without base is not supported
	/// </para>
	/// <para>
	/// Hint: cannot diff
	/// </para>
	/// </remarks>
	public static readonly CommandLineMergeTool tortoisemerge = (CommandLineMergeTool)new CommandLineMergeTool("tortoisemerge", "-base:\"$BASE\" -mine:\"$LOCAL\" -theirs:\"$REMOTE\" -merged:\"$MERGED\"", null, false).Init("tortoisemerge", 20);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool vimdiff = (CommandLineMergeTool)new CommandLineMergeTool("vim", gvimdiff).Init("vimdiff", 21);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool vimdiff2 = (CommandLineMergeTool)new CommandLineMergeTool("vim", gvimdiff2).Init("vimdiff2", 22);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineMergeTool vimdiff3 = (CommandLineMergeTool)new CommandLineMergeTool("vim", gvimdiff3).Init("vimdiff3", 23);

	/// <summary>
	/// See: <see href="http://manual.winmerge.org/Command_line.html">http://manual.winmerge.org/Command_line.html</see>
	/// </summary>
	/// <remarks>
	/// Hint: check how 'mergetool_find_win32_cmd "WinMergeU.exe" "WinMerge"'
	/// works
	/// </remarks>
	public static readonly CommandLineMergeTool winmerge = (CommandLineMergeTool)new CommandLineMergeTool("WinMergeU", "-u -e -dl Local -dr Remote \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", "-u -e -dl Local -dr Remote \"$LOCAL\" \"$REMOTE\" \"$MERGED\"", false).Init("winmerge", 24);

	/// <summary>
	/// See: <see href="http://furius.ca/xxdiff/doc/xxdiff-doc.html">http://furius.ca/xxdiff/doc/xxdiff-doc.html</see>
	/// </summary>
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

	internal CommandLineMergeTool(string path, CommandLineMergeTool from) : this(path, from.GetParameters(true), from.GetParameters(false), from.IsExitCodeTrustable) {
	}

	private readonly string path;

	private readonly string parametersWithBase;

	private readonly string parametersWithoutBase;

	private readonly bool exitCodeTrustable;

	/// <summary>Get path</summary>
	/// <value>path</value>
	public virtual string Path => path;

	/// <summary>Get parameters</summary>
	/// <param name="withBase">return parameters with base present?</param>
	/// <returns>parameters with or without base present</returns>
	public virtual string GetParameters(bool withBase) {
		if (withBase) {
			return parametersWithBase;
		}
		return parametersWithoutBase;
	}

	/// <summary>Whether exit code can be trusted</summary>
	/// <value>parameters</value>
	public virtual bool IsExitCodeTrustable => exitCodeTrustable;

	/// <summary>Whether command with with base present is valid</summary>
	/// <returns>true if command with base present is valid, false otherwise</returns>
	public virtual bool CanMergeWithoutBasePresent() {
		return parametersWithoutBase != null;
	}
}
