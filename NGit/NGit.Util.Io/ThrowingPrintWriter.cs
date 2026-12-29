/*
 * Copyright (C) 2012, Robin Rosenberg <robin.rosenberg@dewire.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using SystemReader = NGit.Util.SystemReader;

/*
 * An alternative PrintWriter that doesn't catch exceptions.
 *
 * @since 2.2
 */
public class ThrowingPrintWriter : Writer {
	private readonly Writer @out;

	private readonly string LF;

	/*
	 * Construct a JGitPrintWriter
	 *
	 * @param out
	 *            the underlying {@link java.io.Writer}
	 */
	public ThrowingPrintWriter(Writer @out) {
		this.@out = @out;
		LF = SystemReader.GetInstance().GetProperty("line.separator");
		//$NON-NLS-1$
	}

	public override void Write(char[] cbuf, int off, int len) {
		@out.Write(cbuf, off, len);
	}

	public override void Flush() {
		@out.Flush();
	}

	public override void Close() {
		@out.Close();
	}

	/*
	 * Print a string and terminate with a line feed.
	 *
	 * @param s
	 *            a {@link java.lang.String} object.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Println(string s) {
		Print(s + LF);
	}

	/*
	 * Print a platform dependent new line
	 *
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Println() {
		Print(LF);
	}

	/*
	 * Print a char
	 *
	 * @param value
	 *            a char.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Print(char value) {
		Print(Strings.ValueOf(value));
	}

	/*
	 * Print an int as string
	 *
	 * @param value
	 *            an int.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Print(int value) {
		Print(Strings.ValueOf(value));
	}

	/*
	 * Print a long as string
	 *
	 * @param value
	 *            a long.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Print(long value) {
		Print(Strings.ValueOf(value));
	}

	/*
	 * Print a short as string
	 *
	 * @param value
	 *            a short.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Print(short value) {
		Print(Strings.ValueOf(value));
	}

	/*
	 * Print a formatted message according to
	 * {@link java.lang.String#format(String, Object...)}.
	 *
	 * @param fmt
	 *            a {@link java.lang.String} object.
	 * @param args
	 *            objects.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Format(string fmt, params object[] args) {
		Print(Strings.Format(fmt, args));
	}

	/*
	 * Print an object's toString representations
	 *
	 * @param any
	 *            an object.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void Print(object any) {
		@out.Write(Strings.ValueOf(any));
	}
}
