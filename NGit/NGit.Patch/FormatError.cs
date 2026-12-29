/*
 * Copyright (C) 2008, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Patch;

using Sharpen;
using RawParseUtils = NGit.Util.RawParseUtils;

/*
 * An error in a patch script
 */
public class FormatError {
	/* Classification of an error. */
	public class Severity : Sharpen.Enum {
		/* The error is unexpected, but can be worked around. */
		public static readonly Severity WARNING = (Severity)new Severity().Init("WARNING", 0);

		/* The error indicates the script is severely flawed. */
		public static readonly Severity ERROR = (Severity)new Severity().Init("ERROR", 1);

		private static readonly Severity[] values_ = { WARNING, ERROR };

		public static Severity[] Values() {
			return (Severity[])values_.Clone();
		}

		public static Severity ValueOf(string name) {
			return (Severity)Sharpen.Enum.ValueOf(typeof(Severity), name);
		}
	}

	private readonly byte[] buf;

	private readonly int offset;

	private readonly FormatError.Severity severity;

	private readonly string message;

	internal FormatError(byte[] buffer, int ptr, FormatError.Severity sev, string msg) {
		buf = buffer;
		offset = ptr;
		severity = sev;
		message = msg;
	}

	/*
	 * Get the severity of the error.
	 *
	 * @return the severity of the error.
	 */
	public virtual FormatError.Severity GetSeverity() {
		return severity;
	}

	/*
	 * Get a message describing the error.
	 *
	 * @return a message describing the error.
	 */
	public virtual string GetMessage() {
		return message;
	}

	/*
	 * Get the byte buffer holding the patch script.
	 *
	 * @return the byte buffer holding the patch script.
	 */
	public virtual byte[] GetBuffer() {
		return buf;
	}

	/*
	 * Get byte offset within {@link #getBuffer()} where the error is.
	 *
	 * @return byte offset within {@link #getBuffer()} where the error is.
	 */
	public virtual int GetOffset() {
		return offset;
	}

	/*
	 * Get line of the patch script the error appears on.
	 *
	 * @return line of the patch script the error appears on.
	 */
	public virtual string GetLineText() {
		int eol = RawParseUtils.NextLF(buf, offset);
		return RawParseUtils.Decode(StandardCharsets.UTF_8, buf, offset, eol);
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append(GetSeverity().Name().ToLowerCase(Locale.ROOT));
		r.Append(": at offset ");
		//$NON-NLS-1$
		r.Append(GetOffset());
		r.Append(": ");
		//$NON-NLS-1$
		r.Append(GetMessage());
		r.Append("\n");
		//$NON-NLS-1$
		r.Append("  in ");
		//$NON-NLS-1$
		r.Append(GetLineText());
		return r.ToString();
	}
}
