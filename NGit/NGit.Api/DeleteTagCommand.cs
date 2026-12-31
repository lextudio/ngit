/*
 * Copyright (C) 2011, Tomasz Zarna <Tomasz.Zarna@pl.ibm.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using IRef = NGit.IRef;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using RefUpdate = NGit.RefUpdate;

/// <summary>
/// Used to delete one or several tags.
///
/// The result of <c>call()</c> is a list with the (full) names of the deleted
/// tags.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-tag.html"/>
public class DeleteTagCommand : GitCommand<List<string>> {
	private readonly Set<string> tags = new HashSet<string>();

	/// <summary>Constructor for DeleteTagCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal DeleteTagCommand(global::NGit.Repository repo) : base(repo) {
	}

	public override List<string> Call() {
		CheckCallable();
		List<string> result = new ArrayList<string>();
		if (tags.IsEmpty()) {
			return result;
		}
		try {
			SetCallable(false);
			foreach (string tagName in tags) {
				if (tagName == null) {
					continue;
				}
				IRef currentRef = repo.FindRef(tagName);
				if (currentRef == null) {
					continue;
				}
				string fullName = currentRef.Name;
				RefUpdate update = repo.UpdateRef(fullName);
				update.IsForceUpdate = true;
				RefUpdate.Result deleteResult = update.Delete();
				bool ok = true;
				switch (deleteResult.Ordinal()) {
				case 8 /* IO_FAILURE */:
				case 1 /* LOCK_FAILURE */:
				case 6 /* REJECTED */:
					ok = false;
					break;
				default:
					break;
				}
				if (ok) {
					result.Add(fullName);
				}
				else {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().deleteTagUnexpectedResult, deleteResult.Name()));
				}
			}
			return result;
		}
		catch (System.IO.IOException ioe) {
			throw new JGitInternalException(ioe.Message, ioe);
		}
	}

	/// <summary>Set names of the tags to delete</summary>
	/// <param name="tags">
	/// the names of the tags to delete; if not set, this will do
	///            nothing; invalid tag names will simply be ignored
	/// </param>
	/// <returns>this instance</returns>
	public virtual DeleteTagCommand SetTags(params string[] tags) {
		CheckCallable();
		this.tags.Clear();
		this.tags.AddAll(Arrays.AsList<string>(tags));
		return this;
	}
}
