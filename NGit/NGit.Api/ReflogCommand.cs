/*
 * Copyright (C) 2011, Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using Constants = NGit.Constants;
using IReflogEntry = NGit.IReflogEntry;
using IReflogReader = NGit.IReflogReader;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitText = NGit.Internal.JGitText;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;

/// <summary>The reflog command</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-reflog.html"/>
public class ReflogCommand : GitCommand<Collection<IReflogEntry>> {
	private string @ref = Constants.Head;

	/// <summary>Constructor for ReflogCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	public ReflogCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>
	/// The ref used for the reflog operation. If no ref is set, the default
	/// value of HEAD will be used.
	/// </summary>
	/// <param name="ref">the name of the <c>Ref</c> to log</param>
	/// <returns><c>this</c></returns>
	public virtual ReflogCommand SetRef(string @ref) {
		CheckCallable();
		this.@ref = @ref;
		return this;
	}

	/// <summary>Run the reflog command</summary>
	public override Collection<IReflogEntry> Call() {
		CheckCallable();
		try {
			IReflogReader reader = repo.RefDatabase.GetReflogReader(@ref);
			if (reader == null) {
				throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, @ref));
			}
			return reader.GetReverseEntries();
		}
		catch (System.IO.IOException e) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().cannotRead, @ref), e);
		}
	}
}
