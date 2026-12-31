/*
 * Copyright (C) 2020, Thomas Wolf <thomas.wolf@paranor.ch> and others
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
using JGitText = NGit.Internal.JGitText;

/// <summary>Common base class for <see cref="CommitBuilder"/> and <see cref="TagBuilder"/>.</summary>
public abstract class ObjectBuilder {
	/// <summary>Byte representation of "encoding".</summary>
	private static readonly byte[] hencoding = Constants.EncodeASCII("encoding");

	//$NON-NLS-1$
	private PersonIdent author;

	private global::NGit.GpgSignature gpgSignature;

	private string message;

	private Charset encoding = StandardCharsets.UTF_8;

	/// <summary>Retrieves the author of this object.</summary>
	/// <value>the author of this object, or <c>null</c> if not set yet</value>
	public virtual PersonIdent Author {
		get {
			return author;
		}
		set {
			author = Objects.RequireNonNull<PersonIdent>(value);
		}
	}

	/// <summary>Retrieves the GPG signature of this object.</summary>
	/// <value>
	/// the GPG signature of this object, or <c>null</c> if the object
	///         is not signed
	/// </value>
	public virtual global::NGit.GpgSignature GpgSignature {
		get {
			return gpgSignature;
		}
		set {
			this.gpgSignature = value;
		}
	}

	/// <summary>Retrieves the complete message of the object.</summary>
	/// <value>the complete message; can be <c>null</c>.</value>
	public virtual string Message {
		get {
			return message;
		}
		set {
			this.message = value;
		}
	}

	/// <summary>Retrieves the encoding that should be used for the message text.</summary>
	/// <value>the encoding that should be used for the message text.</value>
	public virtual Charset Encoding {
		get {
			return encoding;
		}
		set {
			this.encoding = value;
		}
	}

	/// <summary>Format this builder's state as a git object.</summary>
	/// <returns>
	/// this object in the canonical git format, suitable for storage in
	///         a repository.
	/// </returns>
	/// <remarks>
	/// Throws <c>java.io.UnsupportedEncodingException</c> the encoding specified by <see cref="ObjectBuilder.Encoding"/> is not
	///             supported by this Java runtime.
	/// </remarks>
	public abstract byte[] Build();

	/// <summary>
	/// Writes signature to output as per <see href="https://github.com/git/git/blob/master/Documentation/technical/signature-format.txt#L66,L89">gpgsig
	/// header</see>.
	/// </summary>
	/// <param name="in">signature string with line breaks</param>
	/// <param name="out">output stream</param>
	/// <param name="enforceAscii">
	/// whether to throw <see cref="System.ArgumentException"/> if non-ASCII
	///            characters are encountered
	/// </param>
	/// <exception cref="System.IO.IOException">thrown by the output stream</exception>
	/// <exception cref="System.ArgumentException">
	/// if the signature string contains non 7-bit ASCII chars and
	///             <c>enforceAscii == true</c>
	/// </exception>
	/// <remarks>
	/// CRLF and CR will be sanitized to LF and signature will have a hanging
	/// indent of one space starting with line two. A trailing line break is
	/// not written; the caller is supposed to terminate the GPG
	/// signature header by writing a single newline.
	/// </remarks>
	internal static void WriteMultiLineHeader(string @in, OutputStream @out, bool enforceAscii) {
		int length = @in.Length;
		for (int i = 0; i < length; ++i) {
			char ch = @in[i];
			switch (ch) {
			case '\r':
				if (i + 1 < length && @in[i + 1] == '\n') {
					++i;
				}
				if (i + 1 < length) {
					@out.Write('\n');
					@out.Write(' ');
				}
				break;
			case '\n':
				if (i + 1 < length) {
					@out.Write('\n');
					@out.Write(' ');
				}
				break;
			default:
				// sanity check
				if (ch > 127 && enforceAscii) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().notASCIIString, @in));
				}
				@out.Write(ch);
				break;
			}
		}
	}

	/// <summary>Writes an "encoding" header.</summary>
	/// <param name="encoding">to write</param>
	/// <param name="out">to write to</param>
	/// <exception cref="System.IO.IOException">if writing fails</exception>
	internal static void WriteEncoding(Charset encoding, OutputStream @out) {
		if (!IReferences.IsSameObject<Charset>(encoding, StandardCharsets.UTF_8)) {
			@out.Write(hencoding);
			@out.Write(' ');
			@out.Write(Constants.EncodeASCII(encoding.Name()));
			@out.Write('\n');
		}
	}
}
