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

/// <summary>An alternative PrintWriter that doesn't catch exceptions.</summary>
public class ThrowingPrintWriter : Writer {
	private readonly Writer @out;

	private readonly string LF;

	/// <summary>Construct a JGitPrintWriter</summary>
	/// <param name="out">the underlying <c>java.io.Writer</c></param>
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

	/// <summary>Print a string and terminate with a line feed.</summary>
	/// <param name="s">a <c>java.lang.String</c> object.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Println(string s) {
		Print(s + LF);
	}

	/// <summary>Print a platform dependent new line</summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Println() {
		Print(LF);
	}

	/// <summary>Print a char</summary>
	/// <param name="value">a char.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Print(char value) {
		Print(Strings.ValueOf(value));
	}

	/// <summary>Print an int as string</summary>
	/// <param name="value">an int.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Print(int value) {
		Print(Strings.ValueOf(value));
	}

	/// <summary>Print a long as string</summary>
	/// <param name="value">a long.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Print(long value) {
		Print(Strings.ValueOf(value));
	}

	/// <summary>Print a short as string</summary>
	/// <param name="value">a short.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Print(short value) {
		Print(Strings.ValueOf(value));
	}

	/// <summary>
	/// Print a formatted message according to
	/// <c>java.lang.String.format(String, Object...)</c>.
	/// </summary>
	/// <param name="fmt">a <c>java.lang.String</c> object.</param>
	/// <param name="args">objects.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Format(string fmt, params object[] args) {
		Print(Strings.Format(fmt, args));
	}

	/// <summary>Print an object's toString representations</summary>
	/// <param name="any">an object.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Print(object any) {
		@out.Write(Strings.ValueOf(any));
	}
}
