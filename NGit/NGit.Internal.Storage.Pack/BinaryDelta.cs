/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2007, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using QuotedString = NGit.Util.QuotedString;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Recreate a stream from a base stream and a GIT pack delta.</summary>
/// <remarks>
/// This entire class is heavily cribbed from <c>patch-delta.c</c> in the
/// GIT project. The original delta patching code was written by Nicolas Pitre
/// (&lt;nico@cam.org&gt;).
/// </remarks>
public class BinaryDelta {
	/// <summary>Length of the base object in the delta stream.</summary>
	/// <param name="delta">the delta stream, or at least the header of it.</param>
	/// <returns>the base object's size.</returns>
	public static long GetBaseSize(byte[] delta) {
		int p = 0;
		long baseLen = 0;
		int c;
		int shift = 0;
		do {
			c = delta[p++] & 0xff;
			baseLen |= ((long)(c & 0x7f)) << shift;
			shift += 7;
		} while ((c & 0x80) != 0);
		return baseLen;
	}

	/// <summary>Length of the resulting object in the delta stream.</summary>
	/// <param name="delta">the delta stream, or at least the header of it.</param>
	/// <returns>the resulting object's size.</returns>
	public static long GetResultSize(byte[] delta) {
		int p = 0;
		// Skip length of the base object.
		//
		int c;
		do {
			c = delta[p++] & 0xff;
		} while ((c & 0x80) != 0);
		long resLen = 0;
		int shift = 0;
		do {
			c = delta[p++] & 0xff;
			resLen |= ((long)(c & 0x7f)) << shift;
			shift += 7;
		} while ((c & 0x80) != 0);
		return resLen;
	}

	/// <summary>
	/// Apply the changes defined by delta to the data in base, yielding a new
	/// array of bytes.
	/// </summary>
	/// <param name="base">some byte representing an object of some kind.</param>
	/// <param name="delta">
	/// a git pack delta defining the transform from one version to
	///            another.
	/// </param>
	/// <returns>patched base</returns>
	public static byte[] Apply(byte[] @base, byte[] delta) {
		return Apply(@base, delta, null);
	}

	/// <summary>
	/// Apply the changes defined by delta to the data in base, yielding a new
	/// array of bytes.
	/// </summary>
	/// <param name="base">some byte representing an object of some kind.</param>
	/// <param name="delta">
	/// a git pack delta defining the transform from one version to
	///            another.
	/// </param>
	/// <param name="result">
	/// array to store the result into. If null the result will be
	///            allocated and returned.
	/// </param>
	/// <returns>either <c>result</c>, or the result array allocated.</returns>
	public static byte[] Apply(byte[] @base, byte[] delta, byte[] result) {
		int deltaPtr = 0;
		// Length of the base object (a variable length int).
		//
		int baseLen = 0;
		int c;
		int shift = 0;
		do {
			c = delta[deltaPtr++] & 0xff;
			baseLen |= (c & 0x7f) << shift;
			shift += 7;
		} while ((c & 0x80) != 0);
		if (@base.Length != baseLen) {
			throw new System.ArgumentException(JGitText.Get().baseLengthIncorrect);
		}
		// Length of the resulting object (a variable length int).
		//
		int resLen = 0;
		shift = 0;
		do {
			c = delta[deltaPtr++] & 0xff;
			resLen |= (c & 0x7f) << shift;
			shift += 7;
		} while ((c & 0x80) != 0);
		if (result == null) {
			result = new byte[resLen];
		}
		else if (result.Length != resLen) {
			throw new System.ArgumentException(JGitText.Get().resultLengthIncorrect);
		}
		int resultPtr = 0;
		while (deltaPtr < delta.Length) {
			int cmd = delta[deltaPtr++] & 0xff;
			if ((cmd & 0x80) != 0) {
				// Determine the segment of the base which should
				// be copied into the output. The segment is given
				// as an offset and a length.
				//
				int copyOffset = 0;
				if ((cmd & 0x01) != 0) {
					copyOffset = delta[deltaPtr++] & 0xff;
				}
				if ((cmd & 0x02) != 0) {
					copyOffset |= (delta[deltaPtr++] & 0xff) << 8;
				}
				if ((cmd & 0x04) != 0) {
					copyOffset |= (delta[deltaPtr++] & 0xff) << 16;
				}
				if ((cmd & 0x08) != 0) {
					copyOffset |= (delta[deltaPtr++] & 0xff) << 24;
				}
				int copySize = 0;
				if ((cmd & 0x10) != 0) {
					copySize = delta[deltaPtr++] & 0xff;
				}
				if ((cmd & 0x20) != 0) {
					copySize |= (delta[deltaPtr++] & 0xff) << 8;
				}
				if ((cmd & 0x40) != 0) {
					copySize |= (delta[deltaPtr++] & 0xff) << 16;
				}
				if (copySize == 0) {
					copySize = 0x10000;
				}
				JavaSystem.Arraycopy(@base, copyOffset, result, resultPtr, copySize);
				resultPtr += copySize;
			}
			else if (cmd != 0) {
				// Anything else the data is literal within the delta
				// itself.
				//
				JavaSystem.Arraycopy(delta, deltaPtr, result, resultPtr, cmd);
				deltaPtr += cmd;
				resultPtr += cmd;
			}
			else {
				// cmd == 0 has been reserved for future encoding but
				// for now its not acceptable.
				//
				throw new System.ArgumentException(JGitText.Get().unsupportedCommand0);
			}
		}
		return result;
	}

	/// <summary>Format this delta as a human readable string.</summary>
	/// <param name="delta">the delta instruction sequence to format.</param>
	/// <returns>the formatted delta.</returns>
	public static string Format(byte[] delta) {
		return Format(delta, true);
	}

	/// <summary>Format this delta as a human readable string.</summary>
	/// <param name="delta">the delta instruction sequence to format.</param>
	/// <param name="includeHeader">
	/// true if the header (base size and result size) should be
	///            included in the formatting.
	/// </param>
	/// <returns>the formatted delta.</returns>
	public static string Format(byte[] delta, bool includeHeader) {
		StringBuilder r = new StringBuilder();
		int deltaPtr = 0;
		long baseLen = 0;
		int c;
		int shift = 0;
		do {
			c = delta[deltaPtr++] & 0xff;
			baseLen |= ((long)(c & 0x7f)) << shift;
			shift += 7;
		} while ((c & 0x80) != 0);
		long resLen = 0;
		shift = 0;
		do {
			c = delta[deltaPtr++] & 0xff;
			resLen |= ((long)(c & 0x7f)) << shift;
			shift += 7;
		} while ((c & 0x80) != 0);
		if (includeHeader) {
			r.Append("DELTA( BASE=");
			//$NON-NLS-1$
			r.Append(baseLen);
			r.Append(" RESULT=");
			//$NON-NLS-1$
			r.Append(resLen);
			r.Append(" )\n");
			//$NON-NLS-1$
		}
		while (deltaPtr < delta.Length) {
			int cmd = delta[deltaPtr++] & 0xff;
			if ((cmd & 0x80) != 0) {
				// Determine the segment of the base which should
				// be copied into the output. The segment is given
				// as an offset and a length.
				//
				int copyOffset = 0;
				if ((cmd & 0x01) != 0) {
					copyOffset = delta[deltaPtr++] & 0xff;
				}
				if ((cmd & 0x02) != 0) {
					copyOffset |= (delta[deltaPtr++] & 0xff) << 8;
				}
				if ((cmd & 0x04) != 0) {
					copyOffset |= (delta[deltaPtr++] & 0xff) << 16;
				}
				if ((cmd & 0x08) != 0) {
					copyOffset |= (delta[deltaPtr++] & 0xff) << 24;
				}
				int copySize = 0;
				if ((cmd & 0x10) != 0) {
					copySize = delta[deltaPtr++] & 0xff;
				}
				if ((cmd & 0x20) != 0) {
					copySize |= (delta[deltaPtr++] & 0xff) << 8;
				}
				if ((cmd & 0x40) != 0) {
					copySize |= (delta[deltaPtr++] & 0xff) << 16;
				}
				if (copySize == 0) {
					copySize = 0x10000;
				}
				r.Append("  COPY  (");
				//$NON-NLS-1$
				r.Append(copyOffset);
				r.Append(", ");
				//$NON-NLS-1$
				r.Append(copySize);
				r.Append(")\n");
				//$NON-NLS-1$
			}
			else if (cmd != 0) {
				// Anything else the data is literal within the delta
				// itself.
				//
				r.Append("  INSERT(");
				//$NON-NLS-1$
				r.Append(QuotedString.GIT_PATH.Quote(RawParseUtils.Decode(delta, deltaPtr, deltaPtr + cmd)));
				r.Append(")\n");
				//$NON-NLS-1$
				deltaPtr += cmd;
			}
			else {
				// cmd == 0 has been reserved for future encoding but
				// for now its not acceptable.
				//
				throw new System.ArgumentException(JGitText.Get().unsupportedCommand0);
			}
		}
		return r.ToString();
	}
}
