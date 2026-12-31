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

/// <summary>An error in a patch script</summary>
public class FormatError {
	/// <summary>Classification of an error.</summary>
	public class Severity : Sharpen.Enum {
		/// <summary>The error is unexpected, but can be worked around.</summary>
		[Sharpen.JavaName("WARNING")] public static readonly Severity Warning = (Severity)new Severity().Init("WARNING", 0);

		/// <summary>The error indicates the script is severely flawed.</summary>
		[Sharpen.JavaName("ERROR")] public static readonly Severity Error = (Severity)new Severity().Init("ERROR", 1);

		private static readonly Severity[] values_ = { Warning, Error };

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

	/// <summary>Get the severity of the error.</summary>
	/// <returns>the severity of the error.</returns>
	public virtual FormatError.Severity GetSeverity() {
		return severity;
	}

	/// <summary>Get a message describing the error.</summary>
	/// <value>a message describing the error.</value>
	public virtual string Message => message;

	/// <summary>Get the byte buffer holding the patch script.</summary>
	/// <value>the byte buffer holding the patch script.</value>
	public virtual byte[] Buffer => buf;

	/// <summary>Get byte offset within <see cref="FormatError.Buffer"/> where the error is.</summary>
	/// <value>byte offset within <see cref="FormatError.Buffer"/> where the error is.</value>
	public virtual int Offset => offset;

	/// <summary>Get line of the patch script the error appears on.</summary>
	/// <value>line of the patch script the error appears on.</value>
	public virtual string LineText {
		get {
			int eol = RawParseUtils.NextLF(buf, offset);
			return RawParseUtils.Decode(StandardCharsets.UTF_8, buf, offset, eol);
		}
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append(GetSeverity().Name().ToLowerCase(Locale.ROOT));
		r.Append(": at offset ");
		//$NON-NLS-1$
		r.Append(Offset);
		r.Append(": ");
		//$NON-NLS-1$
		r.Append(Message);
		r.Append("\n");
		//$NON-NLS-1$
		r.Append("  in ");
		//$NON-NLS-1$
		r.Append(LineText);
		return r.ToString();
	}
}
