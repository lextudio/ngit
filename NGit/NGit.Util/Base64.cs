//
//  NOTE: The following source code is heavily derived from the
//  iHarder.net public domain Base64 library.  See the original at
//  http://iharder.sourceforge.net/current/java/base64/
//
namespace NGit.Util;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>Encodes and decodes to and from Base64 notation.</summary>
/// <remarks>
/// I am placing this code in the Public Domain. Do with it as you will. This
/// software comes with no guarantees or warranties but with plenty of
/// well-wishing instead! Please visit
/// <see href="http://iharder.net/base64">http://iharder.net/base64</see>
/// periodically to check for updates or to contribute improvements.
/// </remarks>
public class Base64 {
	/// <summary>The equals sign (=) as a byte.</summary>
	[Sharpen.JavaName("EQUALS_SIGN")] private const byte EqualsSign = unchecked((byte)('='));

	/// <summary>Indicates equals sign in encoding.</summary>
	[Sharpen.JavaName("EQUALS_SIGN_DEC")] private const byte EqualsSignDec = unchecked((byte)(-1));

	/// <summary>Indicates white space in encoding.</summary>
	[Sharpen.JavaName("WHITE_SPACE_DEC")] private const byte WhiteSpaceDec = unchecked((byte)(-2));

	/// <summary>Indicates an invalid byte during decoding.</summary>
	[Sharpen.JavaName("INVALID_DEC")] private const byte InvalidDec = unchecked((byte)(-3));

	/// <summary>The 64 valid Base64 values.</summary>
	[Sharpen.JavaName("ENC")] private static readonly byte[] Enc;

	/// <summary>
	/// Translates a Base64 value to either its 6-bit reconstruction value or a
	/// negative number indicating some other meaning. The table is only 7 bits
	/// wide, as the 8th bit is discarded during decoding.
	/// </summary>
	[Sharpen.JavaName("DEC")] private static readonly byte[] Dec;

	/// <summary>Defeats instantiation.</summary>
	private Base64() {
		// Suppress empty block warning.
	}

	/// <summary>
	/// Encodes up to three bytes of the array source and writes the
	/// resulting four Base64 bytes to destination. The source and
	/// destination arrays can be manipulated anywhere along their length by
	/// specifying srcOffset and destOffset. This method
	/// does not check to make sure your arrays are large enough to accommodate
	/// srcOffset + 3 for the source array or
	/// destOffset + 4 for the destination array. The
	/// actual number of significant bytes in your array is given by
	/// numSigBytes.
	/// </summary>
	/// <param name="source">the array to convert</param>
	/// <param name="srcOffset">the index where conversion begins</param>
	/// <param name="numSigBytes">the number of significant bytes in your array</param>
	/// <param name="destination">the array to hold the conversion</param>
	/// <param name="destOffset">the index where output will be put</param>
	private static void Encode3to4(byte[] source, int srcOffset, int numSigBytes, byte[] destination, int destOffset) {
		// We have to shift left 24 in order to flush out the 1's that appear
		// when Java treats a value as negative that is cast from a byte.
		int inBuff = 0;
		switch (numSigBytes) {
		case 3:
			inBuff |= ((sbyte)source[srcOffset + 2] << 24) >>> 24;
			goto case 2;
		//$FALL-THROUGH$
		case 2:
			inBuff |= ((sbyte)source[srcOffset + 1] << 24) >>> 16;
			goto case 1;
		//$FALL-THROUGH$
		case 1:
			inBuff |= ((sbyte)source[srcOffset] << 24) >>> 8;
			break;
		}
		switch (numSigBytes) {
		case 3:
			destination[destOffset] = Enc[(inBuff >>> 18)];
			destination[destOffset + 1] = Enc[(inBuff >>> 12) & 0x3f];
			destination[destOffset + 2] = Enc[(inBuff >>> 6) & 0x3f];
			destination[destOffset + 3] = Enc[(inBuff) & 0x3f];
			break;
		case 2:
			destination[destOffset] = Enc[(inBuff >>> 18)];
			destination[destOffset + 1] = Enc[(inBuff >>> 12) & 0x3f];
			destination[destOffset + 2] = Enc[(inBuff >>> 6) & 0x3f];
			destination[destOffset + 3] = EqualsSign;
			break;
		case 1:
			destination[destOffset] = Enc[(inBuff >>> 18)];
			destination[destOffset + 1] = Enc[(inBuff >>> 12) & 0x3f];
			destination[destOffset + 2] = EqualsSign;
			destination[destOffset + 3] = EqualsSign;
			break;
		}
	}

	/// <summary>Encodes a byte array into Base64 notation.</summary>
	/// <param name="source">The data to convert</param>
	/// <returns>encoded base64 representation of source.</returns>
	public static string EncodeBytes(byte[] source) {
		return EncodeBytes(source, 0, source.Length);
	}

	/// <summary>Encodes a byte array into Base64 notation.</summary>
	/// <param name="source">The data to convert</param>
	/// <param name="off">Offset in array where conversion should begin</param>
	/// <param name="len">Length of data to convert</param>
	/// <returns>encoded base64 representation of source.</returns>
	public static string EncodeBytes(byte[] source, int off, int len) {
		int len43 = len * 4 / 3;
		byte[] outBuff = new byte[len43 + ((len % 3) > 0 ? 4 : 0)];
		int d = 0;
		int e = 0;
		int len2 = len - 2;
		for (; d < len2; d += 3, e += 4) {
			Encode3to4(source, d + off, 3, outBuff, e);
		}
		if (d < len) {
			Encode3to4(source, d + off, len - d, outBuff, e);
			e += 4;
		}
		return Strings.New(outBuff, 0, e, StandardCharsets.UTF_8);
	}

	/// <summary>
	/// Decodes four bytes from array source and writes the resulting
	/// bytes (up to three of them) to destination. The source and
	/// destination arrays can be manipulated anywhere along their length by
	/// specifying srcOffset and destOffset. This method
	/// does not check to make sure your arrays are large enough to accommodate
	/// srcOffset + 4 for the source array or
	/// destOffset + 3 for the destination array. This
	/// method returns the actual number of bytes that were converted from the
	/// Base64 encoding.
	/// </summary>
	/// <param name="source">the array to convert</param>
	/// <param name="srcOffset">the index where conversion begins</param>
	/// <param name="destination">the array to hold the conversion</param>
	/// <param name="destOffset">the index where output will be put</param>
	/// <returns>the number of decoded bytes converted</returns>
	private static int Decode4to3(byte[] source, int srcOffset, byte[] destination, int destOffset) {
		// Example: Dk==
		if (source[srcOffset + 2] == EqualsSign) {
			int outBuff = ((Dec[(sbyte)source[srcOffset]] & 0xFF) << 18) | ((Dec[(sbyte)source[srcOffset + 1]] & 0xFF) << 12);
			destination[destOffset] = (byte)(outBuff >>> 16);
			return 1;
		}
		else if (source[srcOffset + 3] == EqualsSign) {
			int outBuff = ((Dec[(sbyte)source[srcOffset]] & 0xFF) << 18) | ((Dec[(sbyte)source[srcOffset + 1]] & 0xFF) << 12) | ((Dec[(sbyte)source[srcOffset + 2]] & 0xFF) << 6);
			destination[destOffset] = (byte)(outBuff >>> 16);
			destination[destOffset + 1] = (byte)(outBuff >>> 8);
			return 2;
		}
		else {
			int outBuff = ((Dec[(sbyte)source[srcOffset]] & 0xFF) << 18) | ((Dec[(sbyte)source[srcOffset + 1]] & 0xFF) << 12) | ((Dec[(sbyte)source[srcOffset + 2]] & 0xFF) << 6) | ((Dec[(sbyte)source[srcOffset + 3]] & 0xFF));
			destination[destOffset] = (byte)(outBuff >> 16);
			destination[destOffset + 1] = (byte)(outBuff >> 8);
			destination[destOffset + 2] = (byte)outBuff;
			return 3;
		}
	}

	/// <summary>Low-level decoding ASCII characters from a byte array.</summary>
	/// <param name="source">The Base64 encoded data</param>
	/// <param name="off">The offset of where to begin decoding</param>
	/// <param name="len">The length of characters to decode</param>
	/// <returns>decoded data</returns>
	/// <exception cref="System.ArgumentException">the input is not a valid Base64 sequence.</exception>
	public static byte[] Decode(byte[] source, int off, int len) {
		byte[] outBuff = new byte[len * 3 / 4];
		// Upper limit on size of output
		int outBuffPosn = 0;
		byte[] b4 = new byte[4];
		int b4Posn = 0;
		for (int i = off; i < off + len; i++) {
			byte sbiCrop = (byte)(source[i] & 0x7f);
			byte sbiDecode = Dec[(sbyte)sbiCrop];
			if (unchecked((sbyte)EqualsSignDec) <= (sbyte)sbiDecode) {
				b4[b4Posn++] = sbiCrop;
				if (b4Posn > 3) {
					outBuffPosn += Decode4to3(b4, 0, outBuff, outBuffPosn);
					b4Posn = 0;
					// If that was the equals sign, break out of 'for' loop
					if (sbiCrop == EqualsSign) {
						break;
					}
				}
			}
			else if (sbiDecode != WhiteSpaceDec) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().badBase64InputCharacterAt, Integer.ValueOf(i), Integer.ValueOf(source[i] & 0xff)));
			}
		}
		if (outBuff.Length == outBuffPosn) {
			return outBuff;
		}
		byte[] @out = new byte[outBuffPosn];
		JavaSystem.Arraycopy(outBuff, 0, @out, 0, outBuffPosn);
		return @out;
	}

	/// <summary>Decodes data from Base64 notation.</summary>
	/// <param name="s">the string to decode</param>
	/// <returns>the decoded data</returns>
	public static byte[] Decode(string s) {
		byte[] bytes = s.GetBytes(StandardCharsets.UTF_8);
		return Decode(bytes, 0, bytes.Length);
	}

	static Base64() {
		{
			Enc = ("ABCDEFGHIJKLMNOPQRSTUVWXYZ" + "abcdefghijklmnopqrstuvwxyz" + "0123456789" + "+/").GetBytes(StandardCharsets.UTF_8);
			Dec = new byte[128];
			Arrays.Fill(Dec, InvalidDec);
			for (int i = 0; i < 64; i++) {
				Dec[(sbyte)Enc[i]] = (byte)i;
			}
			Dec[(sbyte)EqualsSign] = EqualsSignDec;
			Dec['\t'] = WhiteSpaceDec;
			Dec['\n'] = WhiteSpaceDec;
			Dec['\r'] = WhiteSpaceDec;
			Dec[' '] = WhiteSpaceDec;
		}
	}
}
