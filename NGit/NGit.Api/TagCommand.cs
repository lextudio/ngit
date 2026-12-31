/*
 * Copyright (C) 2010, 2020 Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using ConcurrentRefUpdateException = NGit.Api.Errors.ConcurrentRefUpdateException;
using Constants = NGit.Constants;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using GpgConfig = NGit.GpgConfig;
using IRef = NGit.IRef;
using ISigner = NGit.ISigner;
using InvalidTagNameException = NGit.Api.Errors.InvalidTagNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectInserter = NGit.ObjectInserter;
using PersonIdent = NGit.PersonIdent;
using RefAlreadyExistsException = NGit.Api.Errors.RefAlreadyExistsException;
using RefUpdate = NGit.RefUpdate;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using Signers = NGit.Signers;
using TagBuilder = NGit.TagBuilder;
using UnsupportedSigningFormatException = NGit.Api.Errors.UnsupportedSigningFormatException;

/// <summary>Create/update an annotated tag object or a simple unannotated tag</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-tag.html"/>
/// <remarks>
/// <para>
/// Examples (<c>git</c> is a <see cref="Git"/> instance):
/// </para><para>
/// Create a new tag for the current commit:
///
/// <code>
/// git.tag().setName(&quot;v1.0&quot;).setMessage(&quot;First stable release&quot;).call();
/// </code>
/// </para><para>
///
/// Create a new unannotated tag for the current commit:
///
/// <code>
/// git.tag().setName(&quot;v1.0&quot;).setAnnotated(false).call();
/// </code></para>
/// </remarks>
public class TagCommand : GitCommand<IRef> {
	private RevObject id;

	private string name;

	private string message;

	private PersonIdent tagger;

	private bool? signed;

	private bool forceUpdate;

	private bool? annotated;

	private string signingKey;

	private GpgConfig gpgConfig;

	private ISigner signer;

	private CredentialsProvider credentialsProvider;

	/// <summary>Constructor for TagCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	protected internal TagCommand(global::NGit.Repository repo) : base(repo) {
		this.credentialsProvider = CredentialsProvider.GetDefault();
	}

	/// <summary>
	/// Executes the <c>tag</c> command with all the options and parameters
	/// collected by the setter methods of this class. Each instance of this
	/// class should only be used for one invocation of the command (means: one
	/// call to <c>call()</c>)
	/// </summary>
	public override IRef Call() {
		CheckCallable();
		ProcessOptions();
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			{
				// if no id is set, we should attempt to use HEAD
				if (id == null) {
					global::NGit.ObjectId objectId = repo.Resolve(Constants.Head + "^{commit}");
					//$NON-NLS-1$
					if (objectId == null) {
						throw new NoHeadException(JGitText.Get().tagOnRepoWithoutHEADCurrentlyNotSupported);
					}
					id = revWalk.ParseCommit(objectId);
				}
				if (!IsAnnotated) {
					return UpdateTagRef(id, revWalk, name, "SimpleTag[" + name + " : " + id + "]");
					//$NON-NLS-1$
				}
				// create the tag object
				TagBuilder newTag = new TagBuilder();
				newTag.Tag = name;
				newTag.Message = message;
				newTag.Tagger = tagger;
				newTag.SetObjectId(id);
				if (signer != null) {
					signer.SignObject(repo, gpgConfig, newTag, tagger, signingKey, credentialsProvider);
				}
				// write the tag object
				using (ObjectInserter inserter = repo.NewObjectInserter())
				{
					global::NGit.ObjectId tagId = inserter.Insert(newTag);
					inserter.Flush();
					string tag = newTag.Tag;
					return UpdateTagRef(tagId, revWalk, tag, newTag.ToString());
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfTagCommand, e);
		}
	}

	private IRef UpdateTagRef(global::NGit.ObjectId tagId, RevWalk revWalk, string tagName, string newTagToString) {
		string refName = Constants.RTags + tagName;
		RefUpdate tagRef = repo.UpdateRef(refName);
		tagRef.SetNewObjectId(tagId);
		tagRef.IsForceUpdate = forceUpdate;
		tagRef.SetRefLogMessage("tagged " + name, false);
		//$NON-NLS-1$
		RefUpdate.Result updateResult = tagRef.Update(revWalk);
		switch (updateResult.Ordinal()) {
		case 3 /* NEW */:
		case 4 /* FORCED */:
			return repo.ExactRef(refName);
		case 1 /* LOCK_FAILURE */:
			throw new ConcurrentRefUpdateException(JGitText.Get().couldNotLockHEAD, tagRef.Ref, updateResult);
		case 2 /* NO_CHANGE */:
			if (forceUpdate) {
				return repo.ExactRef(refName);
			}
			throw new RefAlreadyExistsException(MessageFormat.Format(JGitText.Get().tagAlreadyExists, newTagToString), updateResult);
		case 6 /* REJECTED */:
			throw new RefAlreadyExistsException(MessageFormat.Format(JGitText.Get().tagAlreadyExists, newTagToString), updateResult);
		default:
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().updatingRefFailed, refName, newTagToString, updateResult));
		}
	}

	/// <summary>
	/// Sets default values for not explicitly specified options. Then validates
	/// that all required data has been provided.
	/// </summary>
	/// <exception cref="InvalidTagNameException">if the tag name is null or invalid</exception>
	/// <exception cref="UnsupportedSigningFormatException">
	/// if the tag should be signed but <c>gpg.format</c> is not
	///             <see cref="GpgConfig.GpgFormat.Openpgp"/>
	/// </exception>
	private void ProcessOptions() {
		if (name == null || !global::NGit.Repository.IsValidRefName(Constants.RTags + name)) {
			throw new InvalidTagNameException(MessageFormat.Format(JGitText.Get().tagNameInvalid, name == null ? "<null>" : name));
			//$NON-NLS-1$
		}
		if (!IsAnnotated) {
			if ((message != null && !message.IsEmpty()) || tagger != null) {
				throw new JGitInternalException(JGitText.Get().messageAndTaggerNotAllowedInUnannotatedTags);
			}
		}
		else {
			if (tagger == null) {
				tagger = new PersonIdent(repo);
			}
			// Figure out whether to sign.
			if (!(Boolean.FALSE.Equals(signed) && signingKey == null)) {
				if (gpgConfig == null) {
					gpgConfig = new GpgConfig(repo.GetConfig());
				}
				bool doSign = IsSigned || gpgConfig.IsSignAllTags;
				if (!Boolean.TRUE.Equals(annotated) && !doSign) {
					doSign = gpgConfig.IsSignAnnotated;
				}
				if (doSign) {
					if (signer == null) {
						signer = Signers.Get(gpgConfig.KeyFormat);
						if (signer == null) {
							throw new UnsupportedSigningFormatException(MessageFormat.Format(JGitText.Get().signatureTypeUnknown, gpgConfig.KeyFormat.ToConfigValue()));
						}
					}
					// The message of a signed tag must end in a newline because
					// the signature will be appended.
					if (message != null && !message.IsEmpty() && !message.EndsWithOrdinal("\n")) {
						//$NON-NLS-1$
						message += '\n';
					}
				}
			}
		}
	}

	/// <summary>Set the tag <c>name</c>.</summary>
	/// <param name="name">the tag name used for the <c>tag</c></param>
	/// <returns><c>this</c></returns>
	public virtual TagCommand SetName(string name) {
		CheckCallable();
		this.name = name;
		return this;
	}

	/// <summary>Get the tag <c>name</c>.</summary>
	/// <value>the tag name used for the <c>tag</c></value>
	public virtual string Name => name;

	/// <summary>Get the tag <c>message</c>.</summary>
	/// <value>the tag message used for the <c>tag</c></value>
	public virtual string Message => message;

	/// <summary>Set the tag <c>message</c>.</summary>
	/// <param name="message">the tag message used for the <c>tag</c></param>
	/// <returns><c>this</c></returns>
	public virtual TagCommand SetMessage(string message) {
		CheckCallable();
		this.message = message;
		return this;
	}

	/// <summary>
	/// Whether <see cref="TagCommand.SetSigned">setSigned(true)</see> has been called or
	/// whether a <see cref="TagCommand.SetSigningKey">signing key ID</see> has been set;
	/// i.e., whether -s or -u was specified explicitly.
	/// </summary>
	/// <value>whether the tag is signed</value>
	public virtual bool IsSigned => Boolean.TRUE.Equals(signed) || signingKey != null;

	/// <summary>
	/// If set to true the Tag command creates a signed tag object. This
	/// corresponds to the parameter -s (--sign or --no-sign) on the command
	/// line.
	/// </summary>
	/// <param name="signed">whether to sign</param>
	/// <returns><c>this</c></returns>
	/// <remarks>If <c>true</c>, the tag will be a signed annotated tag.</remarks>
	public virtual TagCommand SetSigned(bool signed) {
		CheckCallable();
		this.signed = Boolean.ValueOf(signed);
		return this;
	}

	/// <summary>Sets the <see cref="ISigner"/> to use if the commit is to be signed.</summary>
	/// <param name="signer">to use; if <c>null</c>, the default signer will be used</param>
	/// <returns><c>this</c></returns>
	public virtual TagCommand SetSigner(ISigner signer) {
		CheckCallable();
		this.signer = signer;
		return this;
	}

	/// <summary>
	/// Sets an external <see cref="GpgConfig"/> to use. Whether it will be used is at
	/// the discretion of the <see cref="TagCommand.SetSigner"/>.
	/// </summary>
	/// <param name="config">
	/// to set; if <c>null</c>, the config will be loaded from the
	///            git config of the repository
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual TagCommand SetGpgConfig(GpgConfig config) {
		CheckCallable();
		this.gpgConfig = config;
		return this;
	}

	/// <summary>
	/// Sets the tagger of the tag. If the tagger is null, a PersonIdent will be
	/// created from the info in the repository.
	/// </summary>
	/// <param name="tagger">a <see cref="PersonIdent"/> object.</param>
	/// <returns><c>this</c></returns>
	public virtual TagCommand SetTagger(PersonIdent tagger) {
		CheckCallable();
		this.tagger = tagger;
		return this;
	}

	/// <summary>Get the <c>tagger</c> who created the tag.</summary>
	/// <value>the tagger of the tag</value>
	public virtual PersonIdent Tagger => tagger;

	/// <summary>Get the tag's object id</summary>
	/// <value>the object id of the tag</value>
	public virtual RevObject ObjectId => id;

	/// <summary>
	/// Sets the object id of the tag. If the object id is <c>null</c>, the
	/// commit pointed to from HEAD will be used.
	/// </summary>
	/// <param name="id">a <see cref="RevObject"/> object.</param>
	/// <returns><c>this</c></returns>
	public virtual TagCommand SetObjectId(RevObject id) {
		CheckCallable();
		this.id = id;
		return this;
	}

	/// <summary>Whether this is a forced update</summary>
	/// <value>is this a force update</value>
	public virtual bool IsForceUpdate => forceUpdate;

	/// <summary>
	/// If set to true the Tag command may replace an existing tag object. This
	/// corresponds to the parameter -f on the command line.
	/// </summary>
	/// <param name="forceUpdate">whether this is a forced update</param>
	/// <returns><c>this</c></returns>
	public virtual TagCommand SetForceUpdate(bool forceUpdate) {
		CheckCallable();
		this.forceUpdate = forceUpdate;
		return this;
	}

	/// <summary>Configure this tag to be created as an annotated tag</summary>
	/// <param name="annotated">whether this shall be an annotated tag</param>
	/// <returns><c>this</c></returns>
	public virtual TagCommand SetAnnotated(bool annotated) {
		CheckCallable();
		this.annotated = Boolean.ValueOf(annotated);
		return this;
	}

	/// <summary>Whether this will create an annotated tag.</summary>
	/// <value>
	/// true if this command will create an annotated tag (default is
	///         true)
	/// </value>
	public virtual bool IsAnnotated {
		get {
			bool setExplicitly = Boolean.TRUE.Equals(annotated) || IsSigned;
			if (setExplicitly) {
				return true;
			}
			// Annotated at default (not set explicitly)
			return annotated == null;
		}
	}

	/// <summary>Sets the signing key.</summary>
	/// <param name="signingKey">signing key; <c>null</c> allowed</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// Per spec of <c>user.signingKey</c>: this will be sent to the GPG program
	/// as is, i.e. can be anything supported by the GPG program.
	/// </para>
	/// <para>
	/// Note, if none was set or <c>null</c> is specified a default will be
	/// obtained from the configuration.
	/// </para>
	/// <para>
	/// If set to a non-<c>null</c> value, the tag will be a signed annotated
	/// tag.
	/// </para>
	/// </remarks>
	public virtual TagCommand SetSigningKey(string signingKey) {
		CheckCallable();
		this.signingKey = signingKey;
		return this;
	}

	/// <summary>Retrieves the signing key ID.</summary>
	/// <value>the key ID set, or <c>null</c> if none is set</value>
	public virtual string SigningKey => signingKey;

	/// <summary>Sets a <see cref="CredentialsProvider"/></summary>
	/// <param name="credentialsProvider">
	/// the provider to use when querying for credentials (eg., during
	///            signing)
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual TagCommand SetCredentialsProvider(CredentialsProvider credentialsProvider) {
		CheckCallable();
		this.credentialsProvider = credentialsProvider;
		return this;
	}
}
