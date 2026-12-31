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
using ISignatureVerifier = NGit.ISignatureVerifier;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using SignatureVerifiers = NGit.SignatureVerifiers;
using WrongObjectTypeException = NGit.Api.Errors.WrongObjectTypeException;

/// <summary>A command to verify GPG signatures on tags or commits.</summary>
public class VerifySignatureCommand : GitCommand<Map<string, IVerificationResult>> {
	/// <summary>
	/// Describes what kind of objects shall be handled by a
	/// <see cref="VerifySignatureCommand"/>.
	/// </summary>
	public class VerifyMode : Sharpen.Enum {
		/// <summary>Handle any object type, ignore anything that is not a commit or tag.</summary>
		[Sharpen.JavaName("ANY")] public static readonly VerifyMode Any = (VerifyMode)new VerifyMode().Init("ANY", 0);

		/// <summary>
		/// Handle only commits; throw a <see cref="WrongObjectTypeException"/> for
		/// anything else.
		/// </summary>
		[Sharpen.JavaName("COMMITS")] public static readonly VerifyMode Commits = (VerifyMode)new VerifyMode().Init("COMMITS", 1);

		/// <summary>
		/// Handle only tags; throw a <see cref="WrongObjectTypeException"/> for
		/// anything else.
		/// </summary>
		[Sharpen.JavaName("TAGS")] public static readonly VerifyMode Tags = (VerifyMode)new VerifyMode().Init("TAGS", 2);

		private static readonly VerifyMode[] values_ = { Any, Commits, Tags };

		public static VerifyMode[] Values() {
			return (VerifyMode[])values_.Clone();
		}

		public static VerifyMode ValueOf(string name) {
			return (VerifyMode)Sharpen.Enum.ValueOf(typeof(VerifyMode), name);
		}
	}

	private readonly Set<string> namesToCheck = new HashSet<string>();

	private VerifySignatureCommand.VerifyMode mode = VerifySignatureCommand.VerifyMode.Any;

	private GpgConfig config;

	/// <summary>
	/// Creates a new <see cref="VerifySignatureCommand"/> for the given <see cref="global::NGit.Repository"/>.
	/// </summary>
	/// <param name="repo">to operate on</param>
	public VerifySignatureCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>
	/// Add a name of an object (SHA-1, ref name; anything that can be
	/// <see cref="global::NGit.Repository.Resolve">resolved</see>) to the command to have its
	/// signature verified.
	/// </summary>
	/// <param name="name">to add</param>
	/// <returns><c>this</c></returns>
	public virtual VerifySignatureCommand AddName(string name) {
		CheckCallable();
		namesToCheck.Add(name);
		return this;
	}

	/// <summary>
	/// Add names of objects (SHA-1, ref name; anything that can be
	/// <see cref="global::NGit.Repository.Resolve">resolved</see>) to the command to have their
	/// signatures verified.
	/// </summary>
	/// <param name="names">to add; duplicates will be ignored</param>
	/// <returns><c>this</c></returns>
	public virtual VerifySignatureCommand AddNames(params string[] names) {
		CheckCallable();
		namesToCheck.AddAll(Arrays.AsList<string>(names));
		return this;
	}

	/// <summary>
	/// Add names of objects (SHA-1, ref name; anything that can be
	/// <see cref="global::NGit.Repository.Resolve">resolved</see>) to the command to have their
	/// signatures verified.
	/// </summary>
	/// <param name="names">to add; duplicates will be ignored</param>
	/// <returns><c>this</c></returns>
	public virtual VerifySignatureCommand AddNames(Collection<string> names) {
		CheckCallable();
		namesToCheck.AddAll(names);
		return this;
	}

	/// <summary>Sets the mode of operation for this command.</summary>
	/// <param name="mode">the <see cref="VerifySignatureCommand.VerifyMode"/> to set</param>
	/// <returns><c>this</c></returns>
	public virtual VerifySignatureCommand SetMode(VerifySignatureCommand.VerifyMode mode) {
		CheckCallable();
		this.mode = mode;
		return this;
	}

	/// <summary>Sets an external <see cref="GpgConfig"/> to use.</summary>
	/// <param name="config">
	/// to set; if <c>null</c>, the config will be loaded from the
	///            git config of the repository
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual VerifySignatureCommand SetGpgConfig(GpgConfig config) {
		CheckCallable();
		this.config = config;
		return this;
	}

	/// <summary>
	/// <see cref="global::NGit.Repository.Resolve">Resolves</see> all names added to the
	/// command to git objects and verifies their signature. Non-existing objects
	/// are ignored.
	/// </summary>
	/// <returns>
	/// a map of the given names to the corresponding
	///         <see cref="IVerificationResult"/>, excluding ignored or skipped objects.
	/// </returns>
	/// <exception cref="WrongObjectTypeException">
	/// if a name resolves to an object of a type not allowed by the
	///             <see cref="VerifySignatureCommand.SetMode"/> mode
	/// </exception>
	/// <remarks>
	/// <para>
	/// Depending on the <see cref="VerifySignatureCommand.SetMode"/>, only tags or commits or
	/// any kind of objects are allowed.
	/// </para>
	/// <para>
	/// Unsigned objects are silently skipped.
	/// </para>
	/// </remarks>
	public override Map<string, IVerificationResult> Call() {
		CheckCallable();
		SetCallable(false);
		Map<string, IVerificationResult> result = new HashMap<string, IVerificationResult>();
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
						IVerificationResult verification = VerifyOne(@object);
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

	private IVerificationResult VerifyOne(RevObject @object) {
		int type = @object.Type;
		if (VerifySignatureCommand.VerifyMode.Tags.Equals(mode) && type != Constants.ObjTag) {
			throw new WrongObjectTypeException(@object, Constants.ObjTag);
		}
		else if (VerifySignatureCommand.VerifyMode.Commits.Equals(mode) && type != Constants.ObjCommit) {
			throw new WrongObjectTypeException(@object, Constants.ObjCommit);
		}
		if (type == Constants.ObjCommit || type == Constants.ObjTag) {
			try {
				ISignatureVerifier.SignatureVerification verification = SignatureVerifiers.Verify(repo, config, @object);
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

	internal class Result : IVerificationResult {
		internal readonly System.Exception throwable;

		internal readonly ISignatureVerifier.SignatureVerification verification;

		internal readonly RevObject @object;

		public Result(RevObject @object, ISignatureVerifier.SignatureVerification verification, System.Exception throwable) {
			this.@object = @object;
			this.verification = verification;
			this.throwable = throwable;
		}

		public virtual System.Exception Exception => throwable;

		public virtual ISignatureVerifier.SignatureVerification Verification => verification;

		public virtual RevObject Object => @object;
	}
}
