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
using InvalidTagNameException = NGit.Api.Errors.InvalidTagNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using PersonIdent = NGit.PersonIdent;
using Ref = NGit.Ref;
using RefAlreadyExistsException = NGit.Api.Errors.RefAlreadyExistsException;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using Signer = NGit.Signer;
using Signers = NGit.Signers;
using TagBuilder = NGit.TagBuilder;
using UnsupportedSigningFormatException = NGit.Api.Errors.UnsupportedSigningFormatException;

/*
 * Create/update an annotated tag object or a simple unannotated tag
 * <p>
 * Examples (<code>git</code> is a {@link org.eclipse.jgit.api.Git} instance):
 * <p>
 * Create a new tag for the current commit:
 *
 * <pre>
 * git.tag().setName(&quot;v1.0&quot;).setMessage(&quot;First stable release&quot;).call();
 * </pre>
 * <p>
 *
 * Create a new unannotated tag for the current commit:
 *
 * <pre>
 * git.tag().setName(&quot;v1.0&quot;).setAnnotated(false).call();
 * </pre>
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-tag.html"
 *      >Git documentation about Tag</a>
 */
public class TagCommand : GitCommand<Ref> {
	private RevObject id;

	private string name;

	private string message;

	private PersonIdent tagger;

	private bool? signed;

	private bool forceUpdate;

	private bool? annotated;

	private string signingKey;

	private GpgConfig gpgConfig;

	private Signer signer;

	private CredentialsProvider credentialsProvider;

	/*
	 * <p>Constructor for TagCommand.</p>
	 *
	 * @param repo a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	protected internal TagCommand(Repository repo) : base(repo) {
		this.credentialsProvider = CredentialsProvider.GetDefault();
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code tag} command with all the options and parameters
	 * collected by the setter methods of this class. Each instance of this
	 * class should only be used for one invocation of the command (means: one
	 * call to {@link #call()})
	 *
	 * @since 2.0
	 */
	public override Ref Call() {
		CheckCallable();
		ProcessOptions();
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			{
				// if no id is set, we should attempt to use HEAD
				if (id == null) {
					ObjectId objectId = repo.Resolve(Constants.HEAD + "^{commit}");
					//$NON-NLS-1$
					if (objectId == null) {
						throw new NoHeadException(JGitText.Get().tagOnRepoWithoutHEADCurrentlyNotSupported);
					}
					id = revWalk.ParseCommit(objectId);
				}
				if (!IsAnnotated()) {
					return UpdateTagRef(id, revWalk, name, "SimpleTag[" + name + " : " + id + "]");
					//$NON-NLS-1$
				}
				// create the tag object
				TagBuilder newTag = new TagBuilder();
				newTag.SetTag(name);
				newTag.SetMessage(message);
				newTag.SetTagger(tagger);
				newTag.SetObjectId(id);
				if (signer != null) {
					signer.SignObject(repo, gpgConfig, newTag, tagger, signingKey, credentialsProvider);
				}
				// write the tag object
				using (ObjectInserter inserter = repo.NewObjectInserter())
				{
					ObjectId tagId = inserter.Insert(newTag);
					inserter.Flush();
					string tag = newTag.GetTag();
					return UpdateTagRef(tagId, revWalk, tag, newTag.ToString());
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfTagCommand, e);
		}
	}

	private Ref UpdateTagRef(ObjectId tagId, RevWalk revWalk, string tagName, string newTagToString) {
		string refName = Constants.R_TAGS + tagName;
		RefUpdate tagRef = repo.UpdateRef(refName);
		tagRef.SetNewObjectId(tagId);
		tagRef.SetForceUpdate(forceUpdate);
		tagRef.SetRefLogMessage("tagged " + name, false);
		//$NON-NLS-1$
		RefUpdate.Result updateResult = tagRef.Update(revWalk);
		switch (updateResult.Ordinal()) {
		case 3 /* NEW */:
		case 4 /* FORCED */:
			return repo.ExactRef(refName);
		case 1 /* LOCK_FAILURE */:
			throw new ConcurrentRefUpdateException(JGitText.Get().couldNotLockHEAD, tagRef.GetRef(), updateResult);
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

	/*
	 * Sets default values for not explicitly specified options. Then validates
	 * that all required data has been provided.
	 *
	 * @throws InvalidTagNameException
	 *             if the tag name is null or invalid
	 * @throws UnsupportedSigningFormatException
	 *             if the tag should be signed but {@code gpg.format} is not
	 *             {@link GpgFormat#OPENPGP}
	 */
	private void ProcessOptions() {
		if (name == null || !Repository.IsValidRefName(Constants.R_TAGS + name)) {
			throw new InvalidTagNameException(MessageFormat.Format(JGitText.Get().tagNameInvalid, name == null ? "<null>" : name));
			//$NON-NLS-1$
		}
		if (!IsAnnotated()) {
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
				bool doSign = IsSigned() || gpgConfig.IsSignAllTags();
				if (!Boolean.TRUE.Equals(annotated) && !doSign) {
					doSign = gpgConfig.IsSignAnnotated();
				}
				if (doSign) {
					if (signer == null) {
						signer = Signers.Get(gpgConfig.GetKeyFormat());
						if (signer == null) {
							throw new UnsupportedSigningFormatException(MessageFormat.Format(JGitText.Get().signatureTypeUnknown, gpgConfig.GetKeyFormat().ToConfigValue()));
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

	/*
	 * Set the tag <code>name</code>.
	 *
	 * @param name
	 *            the tag name used for the {@code tag}
	 * @return {@code this}
	 */
	public virtual TagCommand SetName(string name) {
		CheckCallable();
		this.name = name;
		return this;
	}

	/*
	 * Get the tag <code>name</code>.
	 *
	 * @return the tag name used for the <code>tag</code>
	 */
	public virtual string GetName() {
		return name;
	}

	/*
	 * Get the tag <code>message</code>.
	 *
	 * @return the tag message used for the <code>tag</code>
	 */
	public virtual string GetMessage() {
		return message;
	}

	/*
	 * Set the tag <code>message</code>.
	 *
	 * @param message
	 *            the tag message used for the {@code tag}
	 * @return {@code this}
	 */
	public virtual TagCommand SetMessage(string message) {
		CheckCallable();
		this.message = message;
		return this;
	}

	/*
	 * Whether {@link #setSigned(boolean) setSigned(true)} has been called or
	 * whether a {@link #setSigningKey(String) signing key ID} has been set;
	 * i.e., whether -s or -u was specified explicitly.
	 *
	 * @return whether the tag is signed
	 */
	public virtual bool IsSigned() {
		return Boolean.TRUE.Equals(signed) || signingKey != null;
	}

	/*
	 * If set to true the Tag command creates a signed tag object. This
	 * corresponds to the parameter -s (--sign or --no-sign) on the command
	 * line.
	 * <p>
	 * If {@code true}, the tag will be a signed annotated tag.
	 * </p>
	 *
	 * @param signed
	 *            whether to sign
	 * @return {@code this}
	 */
	public virtual TagCommand SetSigned(bool signed) {
		CheckCallable();
		this.signed = Boolean.ValueOf(signed);
		return this;
	}

	/*
	 * Sets the {@link Signer} to use if the commit is to be signed.
	 *
	 * @param signer
	 *            to use; if {@code null}, the default signer will be used
	 * @return {@code this}
	 * @since 7.0
	 */
	public virtual TagCommand SetSigner(Signer signer) {
		CheckCallable();
		this.signer = signer;
		return this;
	}

	/*
	 * Sets an external {@link GpgConfig} to use. Whether it will be used is at
	 * the discretion of the {@link #setSigner(Signer)}.
	 *
	 * @param config
	 *            to set; if {@code null}, the config will be loaded from the
	 *            git config of the repository
	 * @return {@code this}
	 * @since 5.11
	 */
	public virtual TagCommand SetGpgConfig(GpgConfig config) {
		CheckCallable();
		this.gpgConfig = config;
		return this;
	}

	/*
	 * Sets the tagger of the tag. If the tagger is null, a PersonIdent will be
	 * created from the info in the repository.
	 *
	 * @param tagger
	 *            a {@link org.eclipse.jgit.lib.PersonIdent} object.
	 * @return {@code this}
	 */
	public virtual TagCommand SetTagger(PersonIdent tagger) {
		CheckCallable();
		this.tagger = tagger;
		return this;
	}

	/*
	 * Get the <code>tagger</code> who created the tag.
	 *
	 * @return the tagger of the tag
	 */
	public virtual PersonIdent GetTagger() {
		return tagger;
	}

	/*
	 * Get the tag's object id
	 *
	 * @return the object id of the tag
	 */
	public virtual RevObject GetObjectId() {
		return id;
	}

	/*
	 * Sets the object id of the tag. If the object id is {@code null}, the
	 * commit pointed to from HEAD will be used.
	 *
	 * @param id
	 *            a {@link org.eclipse.jgit.revwalk.RevObject} object.
	 * @return {@code this}
	 */
	public virtual TagCommand SetObjectId(RevObject id) {
		CheckCallable();
		this.id = id;
		return this;
	}

	/*
	 * Whether this is a forced update
	 *
	 * @return is this a force update
	 */
	public virtual bool IsForceUpdate() {
		return forceUpdate;
	}

	/*
	 * If set to true the Tag command may replace an existing tag object. This
	 * corresponds to the parameter -f on the command line.
	 *
	 * @param forceUpdate
	 *            whether this is a forced update
	 * @return {@code this}
	 */
	public virtual TagCommand SetForceUpdate(bool forceUpdate) {
		CheckCallable();
		this.forceUpdate = forceUpdate;
		return this;
	}

	/*
	 * Configure this tag to be created as an annotated tag
	 *
	 * @param annotated
	 *            whether this shall be an annotated tag
	 * @return {@code this}
	 * @since 3.0
	 */
	public virtual TagCommand SetAnnotated(bool annotated) {
		CheckCallable();
		this.annotated = Boolean.ValueOf(annotated);
		return this;
	}

	/*
	 * Whether this will create an annotated tag.
	 *
	 * @return true if this command will create an annotated tag (default is
	 *         true)
	 * @since 3.0
	 */
	public virtual bool IsAnnotated() {
		bool setExplicitly = Boolean.TRUE.Equals(annotated) || IsSigned();
		if (setExplicitly) {
			return true;
		}
		// Annotated at default (not set explicitly)
		return annotated == null;
	}

	/*
	 * Sets the signing key.
	 * <p>
	 * Per spec of {@code user.signingKey}: this will be sent to the GPG program
	 * as is, i.e. can be anything supported by the GPG program.
	 * </p>
	 * <p>
	 * Note, if none was set or {@code null} is specified a default will be
	 * obtained from the configuration.
	 * </p>
	 * <p>
	 * If set to a non-{@code null} value, the tag will be a signed annotated
	 * tag.
	 * </p>
	 *
	 * @param signingKey
	 *            signing key; {@code null} allowed
	 * @return {@code this}
	 * @since 5.11
	 */
	public virtual TagCommand SetSigningKey(string signingKey) {
		CheckCallable();
		this.signingKey = signingKey;
		return this;
	}

	/*
	 * Retrieves the signing key ID.
	 *
	 * @return the key ID set, or {@code null} if none is set
	 * @since 5.11
	 */
	public virtual string GetSigningKey() {
		return signingKey;
	}

	/*
	 * Sets a {@link CredentialsProvider}
	 *
	 * @param credentialsProvider
	 *            the provider to use when querying for credentials (eg., during
	 *            signing)
	 * @return {@code this}
	 * @since 5.11
	 */
	public virtual TagCommand SetCredentialsProvider(CredentialsProvider credentialsProvider) {
		CheckCallable();
		this.credentialsProvider = credentialsProvider;
		return this;
	}
}
