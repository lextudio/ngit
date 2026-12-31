/*
 * Copyright (C) 2008, 2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, 2021, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using MutableInteger = NGit.Util.MutableInteger;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using PersonIdent = NGit.PersonIdent;
using RawParseUtils = NGit.Util.RawParseUtils;
using StringUtils = NGit.Util.StringUtils;

/// <summary>An annotated tag.</summary>
public class RevTag : RevObject {
	private static readonly byte[] SIGNATURE_START = Constants.EncodeASCII("-----BEGIN");

	//$NON-NLS-1$
	[Sharpen.JavaName("GPG_SIGNATURE_START")] private static readonly byte[] GpgSignatureStart = Constants.EncodeASCII(Constants.GpgSignaturePrefix);

	[Sharpen.JavaName("CMS_SIGNATURE_START")] private static readonly byte[] CmsSignatureStart = Constants.EncodeASCII(Constants.CmsSignaturePrefix);

	[Sharpen.JavaName("SSH_SIGNATURE_START")] private static readonly byte[] SshSignatureStart = Constants.EncodeASCII(Constants.SshSignaturePrefix);

	/// <summary>
	/// Parse an annotated tag from its canonical format.
	///
	/// This method constructs a temporary revision pool, parses the tag as
	/// supplied, and returns it to the caller. Since the tag was built inside of
	/// a private revision pool its object pointer will be initialized, but will
	/// not have its headers loaded.
	///
	/// Applications are discouraged from using this API. Callers usually need
	/// more than one object. Use
	/// <see cref="RevWalk.ParseTag"/> to obtain
	/// a RevTag from an existing repository.
	/// </summary>
	/// <param name="raw">the canonical formatted tag to be parsed.</param>
	/// <returns>
	/// the parsed tag, in an isolated revision pool that is not
	///         available to the caller.
	/// </returns>
	/// <exception cref="CorruptObjectException">the tag contains a malformed header that cannot be handled.</exception>
	public static RevTag Parse(byte[] raw) {
		return Parse(new RevWalk((ObjectReader)(null)), raw);
	}

	/// <summary>Parse an annotated tag from its canonical format.</summary>
	/// <param name="rw">
	/// the revision pool to allocate the tag within. The tag's object
	///            pointer will be obtained from this pool.
	/// </param>
	/// <param name="raw">
	/// the canonical formatted tag to be parsed. This buffer will be
	///            retained by the returned <c>RevTag</c> and must not be
	///            modified by the caller.
	/// </param>
	/// <returns>
	/// the parsed tag, in an isolated revision pool that is not
	///         available to the caller.
	/// </returns>
	/// <exception cref="CorruptObjectException">the tag contains a malformed header that cannot be handled.</exception>
	/// <remarks>
	/// <para>
	/// This method inserts the tag directly into the caller supplied revision
	/// pool, making it appear as though the tag exists in the repository, even
	/// if it doesn't. The repository under the pool is not affected.
	/// </para><para>
	/// The body of the tag (message, tagger, signature) is always retained in
	/// the returned <c>RevTag</c>, even if the supplied <c>RevWalk</c> has
	/// been configured with <c>setRetainBody(false)</c>.</para>
	/// </remarks>
	public static RevTag Parse(RevWalk rw, byte[] raw) {
		using (ObjectInserter.Formatter fmt = new ObjectInserter.Formatter())
		{
			RevTag r = rw.LookupTag(fmt.IdFor(Constants.ObjTag, raw));
			r.ParseCanonical(rw, raw);
			r.buffer = raw;
			return r;
		}
	}

	private RevObject @object;

	private byte[] buffer;

	private string tagName;

	/// <summary>Create a new tag reference.</summary>
	/// <param name="id">object name for the tag.</param>
	protected internal RevTag(AnyObjectId id) : base(id) {
	}

	internal override void ParseHeaders(RevWalk walk) {
		ParseCanonical(walk, walk.GetCachedBytes(this));
	}

	internal override void ParseBody(RevWalk walk) {
		if (buffer == null) {
			buffer = walk.GetCachedBytes(this);
			if ((flags & RevObject.Parsed) == 0) {
				ParseCanonical(walk, buffer);
			}
		}
	}

	internal virtual void ParseCanonical(RevWalk walk, byte[] rawTag) {
		MutableInteger pos = new MutableInteger();
		int oType;
		pos.value = 53;
		// "object $sha1\ntype "
		oType = Constants.DecodeTypeString(this, rawTag, unchecked((byte)('\n')), pos);
		walk.idBuffer.FromString(rawTag, 7);
		@object = walk.LookupAny(walk.idBuffer, oType);
		int p = pos.value += 4;
		// "tag "
		int nameEnd = RawParseUtils.NextLF(rawTag, p) - 1;
		tagName = RawParseUtils.Decode(StandardCharsets.UTF_8, rawTag, p, nameEnd);
		if (walk.RetainBody) {
			buffer = rawTag;
		}
		flags |= RevObject.Parsed;
	}

	public sealed override int Type => Constants.ObjTag;

	/// <summary>Parse the tagger identity from the raw buffer.</summary>
	/// <value>
	/// identity of the tagger (name, email) and the time the tag
	///         was made by the tagger; null if no tagger line was found.
	/// </value>
	/// <remarks>
	/// This method parses and returns the content of the tagger line, after
	/// taking the tag's character set into account and decoding the tagger
	/// name and email address. This method is fairly expensive and produces a
	/// new PersonIdent instance on each invocation. Callers should invoke this
	/// method only if they are certain they will be outputting the result, and
	/// should cache the return value for as long as necessary to use all
	/// information from it.
	/// </remarks>
	public PersonIdent TaggerIdent {
		get {
			byte[] raw = buffer;
			int nameB = RawParseUtils.Tagger(raw, 0);
			if (nameB < 0) {
				return null;
			}
			return RawParseUtils.ParsePersonIdent(raw, nameB);
		}
	}

	private static int NextStart(byte[] prefix, byte[] buffer, int from) {
		int stop = buffer.Length - prefix.Length + 1;
		int ptr = from;
		if (ptr > 0) {
			ptr = RawParseUtils.NextLF(buffer, ptr - 1);
		}
		while (ptr < stop) {
			int lineStart = ptr;
			bool found = true;
			foreach (byte element in prefix) {
				if (element != buffer[ptr++]) {
					found = false;
					break;
				}
			}
			if (found) {
				return lineStart;
			}
			do {
				ptr = RawParseUtils.NextLF(buffer, ptr);
			} while (ptr < stop && buffer[ptr] == '\n');
		}
		return -1;
	}

	private int SignatureStart {
		get {
			byte[] raw = buffer;
			int msgB = RawParseUtils.TagMessage(raw, 0);
			if (msgB < 0) {
				return msgB;
			}
			// Find the last signature start and return the rest
			int start = NextStart(SIGNATURE_START, raw, msgB);
			if (start < 0) {
				return start;
			}
			int next = RawParseUtils.NextLF(raw, start);
			while (next < raw.Length) {
				int newStart = NextStart(SIGNATURE_START, raw, next);
				if (newStart < 0) {
					break;
				}
				start = newStart;
				next = RawParseUtils.NextLF(raw, start);
			}
			// SIGNATURE_START is just a prefix. Check that it is one of the known
			// full signature start tags.
			if (RawParseUtils.Match(raw, start, GpgSignatureStart) > 0 || RawParseUtils.Match(raw, start, CmsSignatureStart) > 0 || RawParseUtils.Match(raw, start, SshSignatureStart) > 0) {
				return start;
			}
			return -1;
		}
	}

	/// <summary>Parse the GPG signature from the raw buffer.</summary>
	/// <value>
	/// contents of the GPG signature; <c>null</c> if the tag was not
	///         signed.
	/// </value>
	public byte[] RawGpgSignature {
		get {
			byte[] raw = buffer;
			int start = SignatureStart;
			if (start < 0) {
				return null;
			}
			return Arrays.CopyOfRange(raw, start, raw.Length);
		}
	}

	/// <summary>Parse the complete tag message and decode it to a string.</summary>
	/// <value>decoded tag message as a string. Never null.</value>
	/// <remarks>
	/// This method parses and returns the message portion of the tag buffer,
	/// after taking the tag's character set into account and decoding the buffer
	/// using that character set. This method is a fairly expensive operation and
	/// produces a new string on each invocation.
	/// </remarks>
	public string FullMessage {
		get {
			byte[] raw = buffer;
			int msgB = RawParseUtils.TagMessage(raw, 0);
			if (msgB < 0) {
				return "";
				//$NON-NLS-1$
			}
			int signatureStart = SignatureStart;
			int end = signatureStart < 0 ? raw.Length : signatureStart;
			if (end == msgB) {
				return "";
				//$NON-NLS-1$
			}
			return RawParseUtils.Decode(GuessEncoding(), raw, msgB, end);
		}
	}

	/// <summary>Parse the tag message and return the first "line" of it.</summary>
	/// <value>
	/// decoded tag message as a string. Never null. The returned string
	///         does not contain any LFs, even if the first paragraph spanned
	///         multiple lines. Embedded LFs are converted to spaces.
	/// </value>
	/// <remarks>
	/// <para>
	/// The first line is everything up to the first pair of LFs. This is the
	/// "oneline" format, suitable for output in a single line display.
	/// </para><para>
	/// This method parses and returns the message portion of the tag buffer,
	/// after taking the tag's character set into account and decoding the buffer
	/// using that character set. This method is a fairly expensive operation and
	/// produces a new string on each invocation.</para>
	/// </remarks>
	public string ShortMessage {
		get {
			byte[] raw = buffer;
			int msgB = RawParseUtils.TagMessage(raw, 0);
			if (msgB < 0) {
				return "";
				//$NON-NLS-1$
			}
			int msgE = RawParseUtils.EndOfParagraph(raw, msgB);
			int signatureStart = SignatureStart;
			if (signatureStart >= msgB && msgE > signatureStart) {
				msgE = signatureStart;
				if (msgE > msgB) {
					msgE--;
				}
				if (msgB == msgE) {
					return "";
					//$NON-NLS-1$
				}
			}
			string str = RawParseUtils.Decode(GuessEncoding(), raw, msgB, msgE);
			if (RevCommit.HasLF(raw, msgB, msgE)) {
				str = StringUtils.ReplaceLineBreaksWithSpace(str);
			}
			return str;
		}
	}

	private Charset GuessEncoding() {
		try {
			return RawParseUtils.ParseEncoding(buffer);
		}
		catch (IllegalCharsetNameException e) {
			return StandardCharsets.UTF_8;
		}
		catch (UnsupportedCharsetException e) {
			return StandardCharsets.UTF_8;
		}
	}

	/// <summary>Get a reference to the object this tag was placed on.</summary>
	/// <value>object this tag refers to (only looked up, not parsed)</value>
	/// <remarks>
	/// <para>
	/// Note that the returned object has only been looked up (see
	/// <see cref="RevWalk.LookupAny"/>. To
	/// access the contents it needs to be parsed, see
	/// <see cref="RevWalk.ParseHeaders"/> and
	/// <see cref="RevWalk.ParseBody"/>.
	/// </para><para>
	/// As an alternative, use
	/// <see cref="RevWalk.Peel"/> and pass this
	/// <see cref="RevTag"/> to peel it until the first
	/// non-tag object.</para>
	/// </remarks>
	public RevObject Object => @object;

	/// <summary>Get the name of this tag, from the tag header.</summary>
	/// <value>name of the tag, according to the tag header.</value>
	public string TagName => tagName;

	/// <summary>Obtain the raw unparsed tag body (NOTE - THIS IS NOT A COPY).</summary>
	/// <value>
	/// the raw unparsed tag body. This is NOT A COPY. Do not
	///         alter the returned array.
	/// </value>
	/// <remarks>
	/// This method is exposed only to provide very fast, efficient access to
	/// this tag's message buffer. Applications relying on this buffer should be
	/// very careful to ensure they do not modify its contents during their use
	/// of it.
	/// </remarks>
	public byte[] RawBuffer => buffer;

	/// <summary>Discard the message buffer to reduce memory usage.</summary>
	/// <remarks>
	/// After discarding the memory usage of the <c>RevTag</c> is reduced to
	/// only the <see cref="RevTag.Object"/> pointer and <see cref="RevTag.TagName"/>.
	/// Accessing other properties such as <see cref="RevTag.TaggerIdent"/> or either
	/// message function requires reloading the buffer by invoking
	/// <see cref="RevWalk.ParseBody"/>.
	/// </remarks>
	public void DisposeBody() {
		buffer = null;
	}
}
