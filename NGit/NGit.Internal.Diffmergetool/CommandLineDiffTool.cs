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

/// <summary>
/// Pre-defined command line diff tools.
///
/// Adds same diff tools as also pre-defined in C-Git
/// </summary>
/// <remarks>
/// <para>
/// see "git-core\mergetools\"
/// </para>
/// <para>
/// see links to command line parameter description for the tools
/// </para>
///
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
/// vimdiff
/// vimdiff2
/// vimdiff3
/// winmerge
/// xxdiff
/// </code>
/// </remarks>
public class CommandLineDiffTool : Sharpen.Enum {
	/// <summary>
	/// See: <see href="https://www.araxis.com/merge/documentation-windows/command-line.en">https://www.araxis.com/merge/documentation-windows/command-line.en</see>
	/// </summary>
	public static readonly CommandLineDiffTool araxis = (CommandLineDiffTool)new CommandLineDiffTool("compare", "-wait -2 \"$LOCAL\" \"$REMOTE\"").Init("araxis", 0);

	/// <summary>
	/// See: <see href="https://www.scootersoftware.com/v4help/index.html?command_line_reference.html">https://www.scootersoftware.com/v4help/index.html?command_line_reference.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool bc = (CommandLineDiffTool)new CommandLineDiffTool("bcomp", "\"$LOCAL\" \"$REMOTE\"").Init("bc", 1);

	/// <summary>
	/// See: <see href="https://www.scootersoftware.com/v4help/index.html?command_line_reference.html">https://www.scootersoftware.com/v4help/index.html?command_line_reference.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool bc3 = (CommandLineDiffTool)new CommandLineDiffTool("bcompare", bc).Init("bc3", 2);

	/// <summary>
	/// See: <see href="https://www.devart.com/codecompare/docs/index.html?comparing_via_command_line.htm">https://www.devart.com/codecompare/docs/index.html?comparing_via_command_line.htm</see>
	/// </summary>
	public static readonly CommandLineDiffTool codecompare = (CommandLineDiffTool)new CommandLineDiffTool("CodeCompare", "\"$LOCAL\" \"$REMOTE\"").Init("codecompare", 3);

	/// <summary>
	/// See: <see href="https://www.deltawalker.com/integrate/command-line">https://www.deltawalker.com/integrate/command-line</see>
	/// </summary>
	public static readonly CommandLineDiffTool deltawalker = (CommandLineDiffTool)new CommandLineDiffTool("DeltaWalker", "\"$LOCAL\" \"$REMOTE\"").Init("deltawalker", 4);

	/// <summary>
	/// See: <see href="https://sourcegear.com/diffmerge/webhelp/sec__clargs__diff.html">https://sourcegear.com/diffmerge/webhelp/sec__clargs__diff.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool diffmerge = (CommandLineDiffTool)new CommandLineDiffTool("diffmerge", "\"$LOCAL\" \"$REMOTE\"").Init("diffmerge", 5);

	/// <summary>
	/// See: <see href="http://diffuse.sourceforge.net/manual.html#introduction-usage">http://diffuse.sourceforge.net/manual.html#introduction-usage</see>
	/// </summary>
	public static readonly CommandLineDiffTool diffuse = (CommandLineDiffTool)new CommandLineDiffTool("diffuse", "\"$LOCAL\" \"$REMOTE\"").Init("diffuse", 6);

	/// <summary>
	/// See: <see href="http://www.elliecomputing.com/en/OnlineDoc/ecmerge_en/44205167.asp">http://www.elliecomputing.com/en/OnlineDoc/ecmerge_en/44205167.asp</see>
	/// </summary>
	public static readonly CommandLineDiffTool ecmerge = (CommandLineDiffTool)new CommandLineDiffTool("ecmerge", "--default --mode=diff2 \"$LOCAL\" \"$REMOTE\"").Init("ecmerge", 7);

	/// <summary>
	/// See: <see href="https://www.gnu.org/software/emacs/manual/html_node/emacs/Overview-of-Emerge.html">https://www.gnu.org/software/emacs/manual/html_node/emacs/Overview-of-Emerge.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool emerge = (CommandLineDiffTool)new CommandLineDiffTool("emacs", "-f emerge-files-command \"$LOCAL\" \"$REMOTE\"").Init("emerge", 8);

	/// <summary>
	/// See: <see href="https://www.prestosoft.com/ps.asp?page=htmlhelp/edp/command_line_options">https://www.prestosoft.com/ps.asp?page=htmlhelp/edp/command_line_options</see>
	/// </summary>
	public static readonly CommandLineDiffTool examdiff = (CommandLineDiffTool)new CommandLineDiffTool("ExamDiff", "\"$LOCAL\" \"$REMOTE\" -nh").Init("examdiff", 9);

	/// <summary>
	/// See: <see href="https://www.guiffy.com/help/GuiffyHelp/GuiffyCmd.html">https://www.guiffy.com/help/GuiffyHelp/GuiffyCmd.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool guiffy = (CommandLineDiffTool)new CommandLineDiffTool("guiffy", "\"$LOCAL\" \"$REMOTE\"").Init("guiffy", 10);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool gvimdiff = (CommandLineDiffTool)new CommandLineDiffTool("gvimdiff", "\"$LOCAL\" \"$REMOTE\"").Init("gvimdiff", 11);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool gvimdiff2 = (CommandLineDiffTool)new CommandLineDiffTool(gvimdiff).Init("gvimdiff2", 12);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool gvimdiff3 = (CommandLineDiffTool)new CommandLineDiffTool(gvimdiff).Init("gvimdiff3", 13);

	/// <summary>
	/// See: <see href="http://kdiff3.sourceforge.net/doc/documentation.html">http://kdiff3.sourceforge.net/doc/documentation.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool kdiff3 = (CommandLineDiffTool)new CommandLineDiffTool("kdiff3", "--L1 \"$MERGED (A)\" --L2 \"$MERGED (B)\" \"$LOCAL\" \"$REMOTE\"").Init("kdiff3", 14);

	/// <summary>
	/// See: <see href="https://docs.kde.org/trunk5/en/kdesdk/kompare/commandline-options.html">https://docs.kde.org/trunk5/en/kdesdk/kompare/commandline-options.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool kompare = (CommandLineDiffTool)new CommandLineDiffTool("kompare", "\"$LOCAL\" \"$REMOTE\"").Init("kompare", 15);

	/// <summary>See: http://meldmerge.org/help/file-mode.html</summary>
	public static readonly CommandLineDiffTool meld = (CommandLineDiffTool)new CommandLineDiffTool("meld", "\"$LOCAL\" \"$REMOTE\"").Init("meld", 16);

	/// <summary>
	/// See: <see href="http://www.manpagez.com/man/1/opendiff/">http://www.manpagez.com/man/1/opendiff/</see>
	/// </summary>
	/// <remarks>Hint: check the ' | cat' for the call</remarks>
	public static readonly CommandLineDiffTool opendiff = (CommandLineDiffTool)new CommandLineDiffTool("opendiff", "\"$LOCAL\" \"$REMOTE\"").Init("opendiff", 17);

	/// <summary>
	/// See: <see href="https://www.perforce.com/manuals/v15.1/cmdref/p4_merge.html">https://www.perforce.com/manuals/v15.1/cmdref/p4_merge.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool p4merge = (CommandLineDiffTool)new CommandLineDiffTool("p4merge", "\"$LOCAL\" \"$REMOTE\"").Init("p4merge", 18);

	/// <summary>
	/// See: <see href="http://linux.math.tifr.res.in/manuals/man/tkdiff.html">http://linux.math.tifr.res.in/manuals/man/tkdiff.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool tkdiff = (CommandLineDiffTool)new CommandLineDiffTool("tkdiff", "\"$LOCAL\" \"$REMOTE\"").Init("tkdiff", 19);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool vimdiff = (CommandLineDiffTool)new CommandLineDiffTool("vimdiff", gvimdiff).Init("vimdiff", 20);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool vimdiff2 = (CommandLineDiffTool)new CommandLineDiffTool(vimdiff).Init("vimdiff2", 21);

	/// <summary>
	/// See: <see href="http://vimdoc.sourceforge.net/htmldoc/diff.html">http://vimdoc.sourceforge.net/htmldoc/diff.html</see>
	/// </summary>
	public static readonly CommandLineDiffTool vimdiff3 = (CommandLineDiffTool)new CommandLineDiffTool(vimdiff).Init("vimdiff3", 22);

	/// <summary>
	/// See: <see href="http://manual.winmerge.org/Command_line.html">http://manual.winmerge.org/Command_line.html</see>
	/// </summary>
	/// <remarks>
	/// Hint: check how 'mergetool_find_win32_cmd "WinMergeU.exe" "WinMerge"'
	/// works
	/// </remarks>
	public static readonly CommandLineDiffTool winmerge = (CommandLineDiffTool)new CommandLineDiffTool("WinMergeU", "-u -e \"$LOCAL\" \"$REMOTE\"").Init("winmerge", 23);

	/// <summary>
	/// See: <see href="http://furius.ca/xxdiff/doc/xxdiff-doc.html">http://furius.ca/xxdiff/doc/xxdiff-doc.html</see>
	/// </summary>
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

	internal CommandLineDiffTool(CommandLineDiffTool from) : this(from.Path, from.Parameters) {
	}

	internal CommandLineDiffTool(string path, CommandLineDiffTool from) : this(path, from.Parameters) {
	}

	private readonly string path;

	private readonly string parameters;

	/// <summary>Get path</summary>
	/// <value>path</value>
	public virtual string Path => path;

	/// <summary>Get parameters</summary>
	/// <value>parameters as one string</value>
	public virtual string Parameters => parameters;
}
