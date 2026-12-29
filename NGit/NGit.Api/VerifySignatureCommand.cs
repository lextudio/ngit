/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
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
using GpgConfig = NGit.GpgConfig;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using Repository = NGit.Repository;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using SignatureVerifier = NGit.SignatureVerifier;
using SignatureVerifiers = NGit.SignatureVerifiers;
using WrongObjectTypeException = NGit.Api.Errors.WrongObjectTypeException;

/*
 * A command to verify GPG signatures on tags or commits.
 *
 * @since 5.11
 */
public class VerifySignatureCommand : GitCommand<Map<string, VerificationResult>> {
	/*
	 * Describes what kind of objects shall be handled by a
	 * {@link VerifySignatureCommand}.
	 */
	public class VerifyMode : Sharpen.Enum {
		/*
		 * Handle any object type, ignore anything that is not a commit or tag.
		 */
		public static readonly VerifyMode ANY = (VerifyMode)new VerifyMode().Init("ANY", 0);

		/*
		 * Handle only commits; throw a {@link WrongObjectTypeException} for
		 * anything else.
		 */
		public static readonly VerifyMode COMMITS = (VerifyMode)new VerifyMode().Init("COMMITS", 1);

		/*
		 * Handle only tags; throw a {@link WrongObjectTypeException} for
		 * anything else.
		 */
		public static readonly VerifyMode TAGS = (VerifyMode)new VerifyMode().Init("TAGS", 2);

		private static readonly VerifyMode[] values_ = { ANY, COMMITS, TAGS };

		public static VerifyMode[] Values() {
			return (VerifyMode[])values_.Clone();
		}

		public static VerifyMode ValueOf(string name) {
			return (VerifyMode)Sharpen.Enum.ValueOf(typeof(VerifyMode), name);
		}
	}

	private readonly Set<string> namesToCheck = new HashSet<string>();

	private VerifySignatureCommand.VerifyMode mode = VerifySignatureCommand.VerifyMode.ANY;

	private GpgConfig config;

	/*
	 * Creates a new {@link VerifySignatureCommand} for the given {@link Repository}.
	 *
	 * @param repo
	 *            to operate on
	 */
	public VerifySignatureCommand(Repository repo) : base(repo) {
	}

	/*
	 * Add a name of an object (SHA-1, ref name; anything that can be
	 * {@link Repository#resolve(String) resolved}) to the command to have its
	 * signature verified.
	 *
	 * @param name
	 *            to add
	 * @return {@code this}
	 */
	public virtual VerifySignatureCommand AddName(string name) {
		CheckCallable();
		namesToCheck.Add(name);
		return this;
	}

	/*
	 * Add names of objects (SHA-1, ref name; anything that can be
	 * {@link Repository#resolve(String) resolved}) to the command to have their
	 * signatures verified.
	 *
	 * @param names
	 *            to add; duplicates will be ignored
	 * @return {@code this}
	 */
	public virtual VerifySignatureCommand AddNames(params string[] names) {
		CheckCallable();
		namesToCheck.AddAll(Arrays.AsList<string>(names));
		return this;
	}

	/*
	 * Add names of objects (SHA-1, ref name; anything that can be
	 * {@link Repository#resolve(String) resolved}) to the command to have their
	 * signatures verified.
	 *
	 * @param names
	 *            to add; duplicates will be ignored
	 * @return {@code this}
	 */
	public virtual VerifySignatureCommand AddNames(Collection<string> names) {
		CheckCallable();
		namesToCheck.AddAll(names);
		return this;
	}

	/*
	 * Sets the mode of operation for this command.
	 *
	 * @param mode
	 *            the {@link VerifyMode} to set
	 * @return {@code this}
	 */
	public virtual VerifySignatureCommand SetMode(VerifySignatureCommand.VerifyMode mode) {
		CheckCallable();
		this.mode = mode;
		return this;
	}

	/*
	 * Sets an external {@link GpgConfig} to use.
	 *
	 * @param config
	 *            to set; if {@code null}, the config will be loaded from the
	 *            git config of the repository
	 * @return {@code this}
	 * @since 5.11
	 */
	public virtual VerifySignatureCommand SetGpgConfig(GpgConfig config) {
		CheckCallable();
		this.config = config;
		return this;
	}

	/*
	 * {@link Repository#resolve(String) Resolves} all names added to the
	 * command to git objects and verifies their signature. Non-existing objects
	 * are ignored.
	 * <p>
	 * Depending on the {@link #setMode(VerifyMode)}, only tags or commits or
	 * any kind of objects are allowed.
	 * </p>
	 * <p>
	 * Unsigned objects are silently skipped.
	 * </p>
	 *
	 * @return a map of the given names to the corresponding
	 *         {@link VerificationResult}, excluding ignored or skipped objects.
	 * @throws WrongObjectTypeException
	 *             if a name resolves to an object of a type not allowed by the
	 *             {@link #setMode(VerifyMode)} mode
	 */
	public override Map<string, VerificationResult> Call() {
		CheckCallable();
		SetCallable(false);
		Map<string, VerificationResult> result = new HashMap<string, VerificationResult>();
		if (config == null) {
			config = new GpgConfig(repo.GetConfig());
		}
		try {
			using (RevWalk walk = new RevWalk(repo))
			{
				foreach (string toCheck in namesToCheck) {
					ObjectId id = repo.Resolve(toCheck);
					if (id != null && !ObjectId.ZeroId().Equals(id)) {
						RevObject @object;
						try {
							@object = walk.ParseAny(id);
						}
						catch (MissingObjectException e) {
							continue;
						}
						VerificationResult verification = VerifyOne(@object);
						if (verification != null) {
							result.Put(toCheck, verification);
						}
					}
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().signatureVerificationError, e);
		}
		return result;
	}

	private VerificationResult VerifyOne(RevObject @object) {
		int type = @object.GetType();
		if (VerifySignatureCommand.VerifyMode.TAGS.Equals(mode) && type != Constants.OBJ_TAG) {
			throw new WrongObjectTypeException(@object, Constants.OBJ_TAG);
		}
		else if (VerifySignatureCommand.VerifyMode.COMMITS.Equals(mode) && type != Constants.OBJ_COMMIT) {
			throw new WrongObjectTypeException(@object, Constants.OBJ_COMMIT);
		}
		if (type == Constants.OBJ_COMMIT || type == Constants.OBJ_TAG) {
			try {
				SignatureVerifier.SignatureVerification verification = SignatureVerifiers.Verify(repo, config, @object);
				if (verification == null) {
					// Not signed
					return null;
				}
				// Create new result
				return new VerifySignatureCommand.Result(@object, verification, null);
			}
			catch (JGitInternalException e) {
				return new VerifySignatureCommand.Result(@object, null, e);
			}
		}
		return null;
	}

	internal class Result : VerificationResult {
		internal readonly System.Exception throwable;

		internal readonly SignatureVerifier.SignatureVerification verification;

		internal readonly RevObject @object;

		public Result(RevObject @object, SignatureVerifier.SignatureVerification verification, System.Exception throwable) {
			this.@object = @object;
			this.verification = verification;
			this.throwable = throwable;
		}

		public virtual System.Exception GetException() {
			return throwable;
		}

		public virtual SignatureVerifier.SignatureVerification GetVerification() {
			return verification;
		}

		public virtual RevObject GetObject() {
			return @object;
		}
	}
}
