/*
 * Copyright (C) 2011, 2021 IBM Corporation and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using FormatError = NGit.Patch.FormatError;
using JGitText = NGit.Internal.JGitText;
using Patch = NGit.Patch.Patch;
using PatchApplier = NGit.Patch.PatchApplier;
using PatchApplyException = NGit.Api.Errors.PatchApplyException;
using PatchFormatException = NGit.Api.Errors.PatchFormatException;
using Repository = NGit.Repository;

/*
 * Apply a patch to files and/or to the index.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-apply.html"
 *      >Git documentation about apply</a>
 * @since 2.0
 */
public class ApplyCommand : GitCommand<ApplyResult> {
	private InputStream @in;

	/*
	 * Constructs the command.
	 *
	 * @param repo
	 *            the repository this command will be used on
	 */
	internal ApplyCommand(Repository repo) : base(repo) {
		if (repo == null) {
			throw new System.NullReferenceException(JGitText.Get().repositoryIsRequired);
		}
	}

	/*
	 * Set patch
	 *
	 * @param in
	 *            the patch to apply
	 * @return this instance
	 */
	public virtual ApplyCommand SetPatch(InputStream @in) {
		CheckCallable();
		this.@in = @in;
		return this;
	}

	/*
	 * {@inheritDoc}
	 *
	 * <p>
	 * Executes the {@code ApplyCommand} command with all the options and
	 * parameters collected by the setter methods (e.g.
	 * {@link #setPatch(InputStream)} of this class. Each instance of this class
	 * should only be used for one invocation of the command. Don't call this
	 * method twice on an instance.
	 */
	public override ApplyResult Call() {
		CheckCallable();
		SetCallable(false);
		Patch patch = new Patch();
		try {
			using (InputStream inStream = @in)
			{
				patch.Parse(inStream);
				if (!patch.GetErrors().IsEmpty()) {
					throw new PatchFormatException(patch.GetErrors());
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new PatchApplyException(MessageFormat.Format(JGitText.Get().patchApplyException, e.Message), e);
		}
		ApplyResult r = new ApplyResult();
		try {
			PatchApplier patchApplier = new PatchApplier(repo);
			PatchApplier.Result applyResult = patchApplier.ApplyPatch(patch);
			if (!applyResult.GetErrors().IsEmpty()) {
				throw new PatchApplyException(MessageFormat.Format(JGitText.Get().patchApplyException, applyResult.GetErrors()));
			}
			foreach (string p in applyResult.GetPaths()) {
				r.AddUpdatedFile(new File(repo.GetWorkTree(), p));
			}
		}
		catch (System.IO.IOException e) {
			throw new PatchApplyException(MessageFormat.Format(JGitText.Get().patchApplyException, e.Message, e));
		}
		return r;
	}
}
