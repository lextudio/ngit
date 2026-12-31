/*
 * Copyright (c) 2023 Dmitrii Naumenko <dmitrii.naumenko@jetbrains.com>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is aailable at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using FooterLine = NGit.Revwalk.FooterLine;
using RevCommit = NGit.Revwalk.RevCommit;

/// <summary>
/// The interface is used to construct a cherry-picked commit message based on
/// the original commit
/// </summary>
/// <seealso cref="ICherryPickCommitMessageProvider.Original"/>
/// <seealso cref="ICherryPickCommitMessageProvider.OriginalWithReference"/>
[Sharpen.JavaName("CherryPickCommitMessageProvider")]
public interface ICherryPickCommitMessageProvider {
	/// <summary>This provider returns the original commit message</summary>
	[Sharpen.JavaName("ORIGINAL")] public static readonly ICherryPickCommitMessageProvider Original = new CherryPickCommitMessageProviderLambda((a0_) => a0_.FullMessage);

	/// <summary>
	/// This provider returns the original commit message with original commit
	/// hash in SHA-1 form.
	/// Example:
	/// </summary>
	/// <remarks>
	/// <code>
	/// my original commit message
	///
	/// (cherry picked from commit 75355897dc28e9975afed028c1a6d8c6b97b2a3c)
	/// </code>
	///
	/// This is similar to <c>-x</c> flag in git-scm (see <see href="https://git-scm.com/docs/git-cherry-pick#_options">https://git-scm.com/docs/git-cherry-pick#_options</see>)
	/// </remarks>
	[Sharpen.JavaName("ORIGINAL_WITH_REFERENCE")] public static readonly ICherryPickCommitMessageProvider OriginalWithReference = new CherryPickCommitMessageProviderLambda((srcCommit) => {
		string fullMessage = srcCommit.FullMessage;
		// Don't add extra new line after footer (aka trailer)
		// https://stackoverflow.com/questions/70007405/git-log-exclude-cherry-pick-messages-for-trailers
		// https://lore.kernel.org/git/7vmx136cdc.fsf@alter.siamese.dyndns.org
		string separator = ICherryPickCommitMessageProvider.MessageEndsWithFooter(srcCommit) ? "\n" : "\n\n";
		//$NON-NLS-1$//$NON-NLS-2$
		string revisionString = srcCommit.GetName();
		return Strings.Format("%s%s(cherry picked from commit %s)", fullMessage, separator, revisionString);
	});

	/// <param name="srcCommit">original cherry-picked commit</param>
	/// <returns>target cherry-picked commit message</returns>
	string GetCherryPickedCommitMessage(RevCommit srcCommit);

	private static bool MessageEndsWithFooter(RevCommit srcCommit) {
		byte[] rawBuffer = srcCommit.RawBuffer;
		List<FooterLine> footers = srcCommit.FooterLines;
		int maxFooterEnd = footers.Stream().MapToInt(new ToIntFunctionLambda<FooterLine>((a0_) => a0_.EndOffset)).Max().OrElse(-1);
		return rawBuffer.Length == maxFooterEnd;
	}
}

public sealed class CherryPickCommitMessageProviderLambda(System.Func<RevCommit, string> body) : ICherryPickCommitMessageProvider {
	public string GetCherryPickedCommitMessage(RevCommit a0) {
		return body(a0);
	}
}
