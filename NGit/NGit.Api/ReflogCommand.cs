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
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitText = NGit.Internal.JGitText;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using ReflogEntry = NGit.ReflogEntry;
using ReflogReader = NGit.ReflogReader;
using Repository = NGit.Repository;

/*
 * The reflog command
 *
 * @see <a
 *      href="http://www.kernel.org/pub/software/scm/git/docs/git-reflog.html"
 *      >Git documentation about reflog</a>
 */
public class ReflogCommand : GitCommand<Collection<ReflogEntry>> {
	private string @ref = Constants.HEAD;

	/*
	 * Constructor for ReflogCommand.
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	public ReflogCommand(Repository repo) : base(repo) {
	}

	/*
	 * The ref used for the reflog operation. If no ref is set, the default
	 * value of HEAD will be used.
	 *
	 * @param ref
	 *            the name of the {@code Ref} to log
	 * @return {@code this}
	 */
	public virtual ReflogCommand SetRef(string @ref) {
		CheckCallable();
		this.@ref = @ref;
		return this;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Run the reflog command
	 */
	public override Collection<ReflogEntry> Call() {
		CheckCallable();
		try {
			ReflogReader reader = repo.GetRefDatabase().GetReflogReader(@ref);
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
