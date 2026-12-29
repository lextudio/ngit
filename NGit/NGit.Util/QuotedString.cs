/*
 * Copyright (C) 2008, 2019 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using Constants = NGit.Constants;

/*
 * Utility functions related to quoted string handling.
 */
public abstract class QuotedString {
	/* Quoting style that obeys the rules Git applies to file names */
	public static readonly QuotedString.GitPathStyle GIT_PATH = new QuotedString.GitPathStyle(true);

	/*
	 * Quoting style that obeys the rules Git applies to file names when
	 * {@code core.quotePath = false}.
	 *
	 * @since 5.6
	 */
	public static readonly QuotedString GIT_PATH_MINIMAL = new QuotedString.GitPathStyle(false);

	/*
	 * Quoting style used by the Bourne shell.
	 * <p>
	 * Quotes are unconditionally inserted during {@link #quote(String)}. This
	 * protects shell meta-characters like <code>$</code> or <code>~</code> from
	 * being recognized as special.
	 */
	public static readonly QuotedString.BourneStyle BOURNE = new QuotedString.BourneStyle();

	/* Bourne style, but permits <code>~user</code> at the start of the string. */
	public static readonly QuotedString.BourneUserPathStyle BOURNE_USER_PATH = new QuotedString.BourneUserPathStyle();

	/*
	 * Quote an input string by the quoting rules.
	 * <p>
	 * If the input string does not require any quoting, the same String
	 * reference is returned to the caller.
	 * <p>
	 * Otherwise a quoted string is returned, including the opening and closing
	 * quotation marks at the start and end of the string. If the style does not
	 * permit raw Unicode characters then the string will first be encoded in
	 * UTF-8, with unprintable sequences possibly escaped by the rules.
	 *
	 * @param in
	 *            any non-null Unicode string.
	 * @return a quoted string. See above for details.
	 */
	public abstract string Quote(string @in);

	/*
	 * Clean a previously quoted input, decoding the result via UTF-8.
	 * <p>
	 * This method must match quote such that:
	 *
	 * <pre>
	 * a.equals(dequote(quote(a)));
	 * </pre>
	 *
	 * is true for any <code>a</code>.
	 *
	 * @param in
	 *            a Unicode string to remove quoting from.
	 * @return the cleaned string.
	 * @see #dequote(byte[], int, int)
	 */
	public virtual string Dequote(string @in) {
		byte[] b = Constants.Encode(@in);
		return Dequote(b, 0, b.Length);
	}

	/*
	 * Decode a previously quoted input, scanning a UTF-8 encoded buffer.
	 * <p>
	 * This method must match quote such that:
	 *
	 * <pre>
	 * a.equals(dequote(Constants.encode(quote(a))));
	 * </pre>
	 *
	 * is true for any <code>a</code>.
	 * <p>
	 * This method removes any opening/closing quotation marks added by
	 * {@link #quote(String)}.
	 *
	 * @param in
	 *            the input buffer to parse.
	 * @param offset
	 *            first position within <code>in</code> to scan.
	 * @param end
	 *            one position past in <code>in</code> to scan.
	 * @return the cleaned string.
	 */
	public abstract string Dequote(byte[] @in, int offset, int end);

	/*
	 * Quoting style used by the Bourne shell.
	 * <p>
	 * Quotes are unconditionally inserted during {@link #quote(String)}. This
	 * protects shell meta-characters like <code>$</code> or <code>~</code> from
	 * being recognized as special.
	 */
	public class BourneStyle : QuotedString {
		public override string Quote(string @in) {
			StringBuilder r = new StringBuilder();
			r.Append('\'');
			int start = 0;
			int i = 0;
			for (; i < @in.Length; i++) {
				switch (@in[i]) {
				case '\'':
				case '!':
					r.Append(Strings.Chars(@in), start, i);
					r.Append('\'');
					r.Append('\\');
					r.Append(@in[i]);
					r.Append('\'');
					start = i + 1;
					break;
				}
			}
			r.Append(Strings.Chars(@in), start, i);
			r.Append('\'');
			return r.ToString();
		}

		public override string Dequote(byte[] @in, int ip, int ie) {
			bool inquote = false;
			byte[] r = new byte[ie - ip];
			int rPtr = 0;
			while (ip < ie) {
				byte b = @in[ip++];
				switch (b) {
				case unchecked((byte)('\'')):
					inquote = !inquote;
					continue;
				case unchecked((byte)('\\')):
					if (inquote || ip == ie) {
						r[rPtr++] = b;
					}
					else {
						r[rPtr++] = @in[ip++];
					}
					continue;
				default:
					r[rPtr++] = b;
					continue;
				}
			}
			return RawParseUtils.Decode(StandardCharsets.UTF_8, r, 0, rPtr);
		}
	}

	/* Bourne style, but permits <code>~user</code> at the start of the string. */
	public class BourneUserPathStyle : QuotedString.BourneStyle {
		public override string Quote(string @in) {
			if (@in.Matches("^~[A-Za-z0-9_-]+$")) {
				//$NON-NLS-1$
				// If the string is just "~user" we can assume they
				// mean "~user/".
				//
				return @in + "/";
				//$NON-NLS-1$
			}
			if (@in.Matches("^~[A-Za-z0-9_-]*/.*$")) {
				//$NON-NLS-1$
				// If the string is of "~/path" or "~user/path"
				// we must not escape ~/ or ~user/ from the shell.
				//
				int i = @in.IndexOfOrdinal('/') + 1;
				if (i == @in.Length) {
					return @in;
				}
				return @in.SubstringTo(0, i) + base.Quote(@in.Substring(i));
			}
			return base.Quote(@in);
		}
	}

	/* Quoting style that obeys the rules Git applies to file names */
	public sealed class GitPathStyle : QuotedString {
		internal static readonly byte[] quote;

		internal readonly bool quoteHigh;

		public override string Quote(string instr) {
			if (instr.IsEmpty()) {
				return "\"\"";
				//$NON-NLS-1$
			}
			bool reuse = true;
			byte[] @in = Constants.Encode(instr);
			byte[] @out = new byte[4 * @in.Length + 2];
			int o = 0;
			@out[o++] = unchecked((byte)('"'));
			foreach (byte element in @in) {
				int c = element & 0xff;
				if (c < quote.Length) {
					byte style = quote[c];
					if (style == 0) {
						@out[o++] = (byte)c;
						continue;
					}
					if ((sbyte)style > 0) {
						reuse = false;
						@out[o++] = unchecked((byte)('\\'));
						@out[o++] = style;
						continue;
					}
				}
				else if (!quoteHigh) {
					@out[o++] = (byte)c;
					continue;
				}
				reuse = false;
				@out[o++] = unchecked((byte)('\\'));
				@out[o++] = (byte)(((c >> 6) & 3) + '0');
				@out[o++] = (byte)(((c >> 3) & 7) + '0');
				@out[o++] = (byte)(((c >> 0) & 7) + '0');
			}
			if (reuse) {
				return instr;
			}
			@out[o++] = unchecked((byte)('"'));
			return Strings.New(@out, 0, o, StandardCharsets.UTF_8);
		}

		public override string Dequote(byte[] @in, int inPtr, int inEnd) {
			if (2 <= inEnd - inPtr && @in[inPtr] == '"' && @in[inEnd - 1] == '"') {
				return Dq(@in, inPtr + 1, inEnd - 1);
			}
			return RawParseUtils.Decode(StandardCharsets.UTF_8, @in, inPtr, inEnd);
		}

		internal static string Dq(byte[] @in, int inPtr, int inEnd) {
			byte[] r = new byte[inEnd - inPtr];
			int rPtr = 0;
			while (inPtr < inEnd) {
				byte b = @in[inPtr++];
				if (b != '\\') {
					r[rPtr++] = b;
					continue;
				}
				if (inPtr == inEnd) {
					// Lone trailing backslash. Treat it as a literal.
					//
					r[rPtr++] = unchecked((byte)('\\'));
					break;
				}
				switch (@in[inPtr++]) {
				case unchecked((byte)('a')):
					r[rPtr++] = 0x07;
					continue;
				case unchecked((byte)('b')):
					r[rPtr++] = unchecked((byte)('\u0008'));
					continue;
				case unchecked((byte)('f')):
					r[rPtr++] = unchecked((byte)('\u000c'));
					continue;
				case unchecked((byte)('n')):
					r[rPtr++] = unchecked((byte)('\n'));
					continue;
				case unchecked((byte)('r')):
					r[rPtr++] = unchecked((byte)('\r'));
					continue;
				case unchecked((byte)('t')):
					r[rPtr++] = unchecked((byte)('\t'));
					continue;
				case unchecked((byte)('v')):
					r[rPtr++] = 0x0B;
					continue;
				case unchecked((byte)('\\')):
				case unchecked((byte)('"')):
					r[rPtr++] = @in[inPtr - 1];
					continue;
				case unchecked((byte)('0')):
				case unchecked((byte)('1')):
				case unchecked((byte)('2')):
				case unchecked((byte)('3')):
					{
						int cp = (sbyte)@in[inPtr - 1] - '0';
						for (int n = 1; n < 3 && inPtr < inEnd; n++) {
							byte c = @in[inPtr];
							if ('0' <= (sbyte)c && (sbyte)c <= '7') {
								cp <<= 3;
								cp |= (sbyte)c - '0';
								inPtr++;
							}
							else {
								break;
							}
						}
						r[rPtr++] = (byte)cp;
						continue;
					}
				default:
					// Any other code is taken literally.
					//
					r[rPtr++] = unchecked((byte)('\\'));
					r[rPtr++] = @in[inPtr - 1];
					continue;
				}
			}
			return RawParseUtils.Decode(StandardCharsets.UTF_8, r, 0, rPtr);
		}

		internal GitPathStyle(bool doQuote) {
			quoteHigh = doQuote;
		}

		static GitPathStyle() {
			{
				quote = new byte[128];
				Arrays.Fill(quote, unchecked((byte)(-1)));
				for (int i = '0'; i <= '9'; i++) {
					quote[i] = 0;
				}
				for (int i = 'a'; i <= 'z'; i++) {
					quote[i] = 0;
				}
				for (int i = 'A'; i <= 'Z'; i++) {
					quote[i] = 0;
				}
				quote[' '] = 0;
				quote['$'] = 0;
				quote['%'] = 0;
				quote['&'] = 0;
				quote['*'] = 0;
				quote['+'] = 0;
				quote[','] = 0;
				quote['-'] = 0;
				quote['.'] = 0;
				quote['/'] = 0;
				quote[':'] = 0;
				quote[';'] = 0;
				quote['='] = 0;
				quote['?'] = 0;
				quote['@'] = 0;
				quote['_'] = 0;
				quote['^'] = 0;
				quote['|'] = 0;
				quote['~'] = 0;
				quote['\u0007'] = unchecked((byte)('a'));
				quote['\u0008'] = unchecked((byte)('b'));
				quote['\u000c'] = unchecked((byte)('f'));
				quote['\n'] = unchecked((byte)('n'));
				quote['\r'] = unchecked((byte)('r'));
				quote['\t'] = unchecked((byte)('t'));
				quote['\u000b'] = unchecked((byte)('v'));
				quote['\\'] = unchecked((byte)('\\'));
				quote['"'] = unchecked((byte)('"'));
			}
		}
	}
}
