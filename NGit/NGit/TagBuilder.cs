/*
 * Copyright (C) 2006, 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2010, 2020, Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using References = NGit.Util.References;
using RevObject = NGit.Revwalk.RevObject;

/*
 * Mutable builder to construct an annotated tag recording a project state.
 *
 * Applications should use this object when they need to manually construct a
 * tag and want precise control over its fields.
 *
 * To read a tag object, construct a {@link org.eclipse.jgit.revwalk.RevWalk}
 * and obtain a {@link org.eclipse.jgit.revwalk.RevTag} instance by calling
 * {@link org.eclipse.jgit.revwalk.RevWalk#parseTag(AnyObjectId)}.
 */
public class TagBuilder : ObjectBuilder {
	private static readonly byte[] hobject = Constants.EncodeASCII("object");

	//$NON-NLS-1$
	private static readonly byte[] htype = Constants.EncodeASCII("type");

	//$NON-NLS-1$
	private static readonly byte[] htag = Constants.EncodeASCII("tag");

	//$NON-NLS-1$
	private static readonly byte[] htagger = Constants.EncodeASCII("tagger");

	//$NON-NLS-1$
	private ObjectId @object;

	private int type = Constants.OBJ_BAD;

	private string tag;

	/*
	 * Get the type of object this tag refers to.
	 *
	 * @return the type of object this tag refers to.
	 */
	public virtual int GetObjectType() {
		return type;
	}

	/*
	 * Get the object this tag refers to.
	 *
	 * @return the object this tag refers to.
	 */
	public virtual ObjectId GetObjectId() {
		return @object;
	}

	/*
	 * Set the object this tag refers to, and its type.
	 *
	 * @param obj
	 *            the object.
	 * @param objType
	 *            the type of {@code obj}. Must be a valid type code.
	 */
	public virtual void SetObjectId(AnyObjectId obj, int objType) {
		@object = obj.Copy();
		type = objType;
	}

	/*
	 * Set the object this tag refers to, and infer its type.
	 *
	 * @param obj
	 *            the object the tag will refer to.
	 */
	public virtual void SetObjectId(RevObject obj) {
		SetObjectId(obj, obj.GetType());
	}

	/*
	 * Get short name of the tag (no {@code refs/tags/} prefix).
	 *
	 * @return short name of the tag (no {@code refs/tags/} prefix).
	 */
	public virtual string GetTag() {
		return tag;
	}

	/*
	 * Set the name of this tag.
	 *
	 * @param shortName
	 *            new short name of the tag. This short name should not start
	 *            with {@code refs/} as typically a tag is stored under the
	 *            reference derived from {@code "refs/tags/" + getTag()}.
	 */
	public virtual void SetTag(string shortName) {
		this.tag = shortName;
	}

	/*
	 * Get creator of this tag.
	 *
	 * @return creator of this tag. May be null.
	 */
	public virtual PersonIdent GetTagger() {
		return GetAuthor();
	}

	/*
	 * Set the creator of this tag.
	 *
	 * @param taggerIdent
	 *            the creator. May be null.
	 */
	public virtual void SetTagger(PersonIdent taggerIdent) {
		SetAuthor(taggerIdent);
	}

	/*
	 * Format this builder's state as an annotated tag object.
	 *
	 * @return this object in the canonical annotated tag format, suitable for
	 *         storage in a repository.
	 */
	public override byte[] Build() {
		ByteArrayOutputStream os = new ByteArrayOutputStream();
		try {
			using (OutputStreamWriter w = new OutputStreamWriter(os, GetEncoding()))
			{
				os.Write(hobject);
				os.Write(' ');
				GetObjectId().CopyTo(os);
				os.Write('\n');
				os.Write(htype);
				os.Write(' ');
				os.Write(Constants.EncodeASCII(Constants.TypeString(GetObjectType())));
				os.Write('\n');
				os.Write(htag);
				os.Write(' ');
				w.Write(GetTag());
				w.Flush();
				os.Write('\n');
				if (GetTagger() != null) {
					os.Write(htagger);
					os.Write(' ');
					w.Write(GetTagger().ToExternalString());
					w.Flush();
					os.Write('\n');
				}
				ObjectBuilder.WriteEncoding(GetEncoding(), os);
				os.Write('\n');
				string msg = GetMessage();
				if (msg != null) {
					w.Write(msg);
					w.Flush();
				}
				GpgSignature signature = GetGpgSignature();
				if (signature != null) {
					if (msg != null && !msg.IsEmpty() && !msg.EndsWithOrdinal("\n")) {
						//$NON-NLS-1$
						// If signed, the message *must* end with a linefeed
						// character, otherwise signature verification will fail.
						// (The signature will have been computed over the payload
						// containing the message without LF, but will be verified
						// against a payload with the LF.) The signature must start
						// on a new line.
						throw new JGitInternalException(JGitText.Get().signedTagMessageNoLf);
					}
					string externalForm = signature.ToExternalString();
					w.Write(externalForm);
					w.Flush();
					if (!externalForm.EndsWithOrdinal("\n")) {
						//$NON-NLS-1$
						os.Write('\n');
					}
				}
			}
		}
		catch (System.IO.IOException err) {
			// This should never occur, the only way to get it above is
			// for the ByteArrayOutputStream to throw, but it doesn't.
			//
			throw new Sharpen.RuntimeException(Throwables.TextOf(err), err);
		}
		return os.ToByteArray();
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append("Tag");
		r.Append("={\n");
		r.Append("object ");
		r.Append(@object != null ? @object.Name() : "NOT_SET");
		r.Append("\n");
		r.Append("type ");
		r.Append(@object != null ? Constants.TypeString(type) : "NOT_SET");
		r.Append("\n");
		r.Append("tag ");
		r.Append(tag != null ? tag : "NOT_SET");
		r.Append("\n");
		if (GetTagger() != null) {
			r.Append("tagger ");
			r.Append(GetTagger());
			r.Append("\n");
		}
		Charset encoding = GetEncoding();
		if (!References.IsSameObject<Charset>(encoding, StandardCharsets.UTF_8)) {
			r.Append("encoding ");
			r.Append(encoding.Name());
			r.Append("\n");
		}
		r.Append("\n");
		r.Append(GetMessage() != null ? GetMessage() : "");
		GpgSignature signature = GetGpgSignature();
		r.Append(signature != null ? signature.ToExternalString() : "");
		r.Append("}");
		return r.ToString();
	}
}
