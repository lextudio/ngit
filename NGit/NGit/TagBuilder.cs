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
using IReferences = NGit.Util.IReferences;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Mutable builder to construct an annotated tag recording a project state.
///
/// Applications should use this object when they need to manually construct a
/// tag and want precise control over its fields.
///
/// To read a tag object, construct a <see cref="RevWalk"/>
/// and obtain a <see cref="RevTag"/> instance by calling
/// <see cref="RevWalk.ParseTag"/>.
/// </summary>
public class TagBuilder : ObjectBuilder {
	private static readonly byte[] hobject = Constants.EncodeASCII("object");

	//$NON-NLS-1$
	private static readonly byte[] htype = Constants.EncodeASCII("type");

	//$NON-NLS-1$
	private static readonly byte[] htag = Constants.EncodeASCII("tag");

	//$NON-NLS-1$
	private static readonly byte[] htagger = Constants.EncodeASCII("tagger");

	//$NON-NLS-1$
	private global::NGit.ObjectId @object;

	private int type = Constants.ObjBad;

	private string tag;

	/// <summary>Get the type of object this tag refers to.</summary>
	/// <value>the type of object this tag refers to.</value>
	public virtual int ObjectType => type;

	/// <summary>Get the object this tag refers to.</summary>
	/// <value>the object this tag refers to.</value>
	public virtual global::NGit.ObjectId ObjectId => @object;

	/// <summary>Set the object this tag refers to, and its type.</summary>
	/// <param name="obj">the object.</param>
	/// <param name="objType">the type of <c>obj</c>. Must be a valid type code.</param>
	public virtual void SetObjectId(AnyObjectId obj, int objType) {
		@object = obj.Copy();
		type = objType;
	}

	/// <summary>Set the object this tag refers to, and infer its type.</summary>
	/// <param name="obj">the object the tag will refer to.</param>
	public virtual void SetObjectId(RevObject obj) {
		SetObjectId(obj, obj.Type);
	}

	/// <summary>Get short name of the tag (no <c>refs/tags/</c> prefix).</summary>
	/// <value>short name of the tag (no <c>refs/tags/</c> prefix).</value>
	public virtual string Tag {
		get {
			return tag;
		}
		set {
			this.tag = value;
		}
	}

	/// <summary>Get creator of this tag.</summary>
	/// <value>creator of this tag. May be null.</value>
	public virtual PersonIdent Tagger {
		get {
			return Author;
		}
		set {
			Author = value;
		}
	}

	/// <summary>Format this builder's state as an annotated tag object.</summary>
	/// <returns>
	/// this object in the canonical annotated tag format, suitable for
	///         storage in a repository.
	/// </returns>
	public override byte[] Build() {
		ByteArrayOutputStream os = new ByteArrayOutputStream();
		try {
			using (OutputStreamWriter w = new OutputStreamWriter(os, Encoding))
			{
				os.Write(hobject);
				os.Write(' ');
				ObjectId.CopyTo(os);
				os.Write('\n');
				os.Write(htype);
				os.Write(' ');
				os.Write(Constants.EncodeASCII(Constants.TypeString(ObjectType)));
				os.Write('\n');
				os.Write(htag);
				os.Write(' ');
				w.Write(Tag);
				w.Flush();
				os.Write('\n');
				if (Tagger != null) {
					os.Write(htagger);
					os.Write(' ');
					w.Write(Tagger.ToExternalString());
					w.Flush();
					os.Write('\n');
				}
				ObjectBuilder.WriteEncoding(Encoding, os);
				os.Write('\n');
				string msg = Message;
				if (msg != null) {
					w.Write(msg);
					w.Flush();
				}
				global::NGit.GpgSignature signature = GpgSignature;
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
		if (Tagger != null) {
			r.Append("tagger ");
			r.Append(Tagger);
			r.Append("\n");
		}
		Charset encoding = Encoding;
		if (!IReferences.IsSameObject<Charset>(encoding, StandardCharsets.UTF_8)) {
			r.Append("encoding ");
			r.Append(encoding.Name());
			r.Append("\n");
		}
		r.Append("\n");
		r.Append(Message != null ? Message : "");
		global::NGit.GpgSignature signature = GpgSignature;
		r.Append(signature != null ? signature.ToExternalString() : "");
		r.Append("}");
		return r.ToString();
	}
}
