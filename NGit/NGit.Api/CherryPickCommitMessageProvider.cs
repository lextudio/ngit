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

/*
 * The interface is used to construct a cherry-picked commit message based on
 * the original commit
 *
 * @see #ORIGINAL
 * @see #ORIGINAL_WITH_REFERENCE
 * @since 6.9
 */
public interface CherryPickCommitMessageProvider {
	/*
	 * This provider returns the original commit message
	 */
	public static readonly CherryPickCommitMessageProvider ORIGINAL = new CherryPickCommitMessageProviderLambda((a0_) => a0_.GetFullMessage());

	/*
	 * This provider returns the original commit message with original commit
	 * hash in SHA-1 form.<br>
	 * Example:
	 *
	 * <pre>
	 * <code>my original commit message
	 *
	 * (cherry picked from commit 75355897dc28e9975afed028c1a6d8c6b97b2a3c)</code>
	 * </pre>
	 *
	 * This is similar to <code>-x</code> flag in git-scm (see <a href=
	 * "https://git-scm.com/docs/git-cherry-pick#_options">https://git-scm.com/docs/git-cherry-pick#_options</a>)
	 */
	public static readonly CherryPickCommitMessageProvider ORIGINAL_WITH_REFERENCE = new CherryPickCommitMessageProviderLambda((srcCommit) => {
		string fullMessage = srcCommit.GetFullMessage();
		// Don't add extra new line after footer (aka trailer)
		// https://stackoverflow.com/questions/70007405/git-log-exclude-cherry-pick-messages-for-trailers
		// https://lore.kernel.org/git/7vmx136cdc.fsf@alter.siamese.dyndns.org
		string separator = CherryPickCommitMessageProvider.MessageEndsWithFooter(srcCommit) ? "\n" : "\n\n";
		//$NON-NLS-1$//$NON-NLS-2$
		string revisionString = srcCommit.GetName();
		return Strings.Format("%s%s(cherry picked from commit %s)", fullMessage, separator, revisionString);
	});

	/*
	 * @param srcCommit
	 *            original cherry-picked commit
	 * @return target cherry-picked commit message
	 */
	string GetCherryPickedCommitMessage(RevCommit srcCommit);

	private static bool MessageEndsWithFooter(RevCommit srcCommit) {
		byte[] rawBuffer = srcCommit.GetRawBuffer();
		List<FooterLine> footers = srcCommit.GetFooterLines();
		int maxFooterEnd = footers.Stream().MapToInt(new ToIntFunctionLambda<FooterLine>((a0_) => a0_.GetEndOffset())).Max().OrElse(-1);
		return rawBuffer.Length == maxFooterEnd;
	}
}

public sealed class CherryPickCommitMessageProviderLambda(System.Func<RevCommit, string> body) : CherryPickCommitMessageProvider {
	public string GetCherryPickedCommitMessage(RevCommit a0) {
		return body(a0);
	}
}
