using System.Globalization;
using System.Text;

namespace NGit.Gpg.Bc;

/// <summary>A list or a string of bytes, in which GnuPG writes private keys: "(11:private-key(3:rsa ...))", or the same for people: "(private-key (rsa (n #00AB#) ...))".</summary>
sealed class SExpression
{
	const int maxDepth = 20;

	SExpression(byte[]? bytes, List<SExpression>? parts) => (Bytes, Parts) = (bytes, parts ?? []);

	/// <summary>Null for a list.</summary>
	public byte[]? Bytes { get; }
	public List<SExpression> Parts { get; }

	/// <summary>The word that a list begins with, or the text of a string.</summary>
	public string? Name => Bytes != null ? Encoding.Latin1.GetString(Bytes) : Parts.Count > 0 && Parts[0].Bytes is { } first ? Encoding.Latin1.GetString(first) : null;

	public static SExpression List(IEnumerable<SExpression> parts) => new(null, [.. parts]);

	/// <summary>The list in this one with that name.</summary>
	public SExpression? Find(string name) => Parts.FirstOrDefault(p => p.Bytes == null && p.Name == name);

	/// <summary>The value in "(name value)".</summary>
	public byte[] Value(string name) => Find(name) is { Parts: [_, { Bytes: { } value }, ..] } ? value : throw new InvalidDataException($"The key has no \"{name}\".");

	/// <summary>The canonical form, which GnuPG makes digests of.</summary>
	public byte[] Encode()
	{
		var to = new MemoryStream();
		Write(this);
		return to.ToArray();

		void Write(SExpression one)
		{
			if (one.Bytes is { } bytes) {
				to.Write(Encoding.ASCII.GetBytes(bytes.Length.ToString(CultureInfo.InvariantCulture) + ":"));
				to.Write(bytes);
				return;
			}
			to.WriteByte((byte)'(');
			one.Parts.ForEach(Write);
			to.WriteByte((byte)')');
		}
	}

	/// <summary>Reads the first expression; what follows is not looked at.</summary>
	public static SExpression Parse(ReadOnlySpan<byte> text)
	{
		int at = 0;
		return Parse(text, ref at, 0);
	}

	static SExpression Parse(ReadOnlySpan<byte> text, ref int at, int depth)
	{
		if (depth > maxDepth)
			throw new InvalidDataException("The key has too many levels.");
		SkipSpace(text, ref at);
		switch (Peek(text, at)) {
			case (byte)'(':
				at++;
				var parts = new List<SExpression>();
				while (true) {
					SkipSpace(text, ref at);
					if (Peek(text, at) == ')') {
						at++;
						return new(null, parts);
					}
					parts.Add(Parse(text, ref at, depth + 1));
				}
			case (byte)'#':
				var digits = new StringBuilder();
				for (at++; Peek(text, at) is var digit && digit != '#'; at++) {
					if (!IsSpace(digit))
						digits.Append((char)digit);
				}
				at++;
				return new(FromHex(digits.ToString()), null);
			case (byte)'"':
				var quoted = new List<byte>();
				for (at++; Peek(text, at) is var c && c != '"'; at++)
					quoted.Add(c == '\\' ? Unescape(text, ref at) : c);
				at++;
				return new([.. quoted], null);
			case >= (byte)'0' and <= (byte)'9':
				int length = 0;
				for (; Peek(text, at) is >= (byte)'0' and <= (byte)'9' and var digit; at++) {
					if ((length = length * 10 + digit - '0') > text.Length)
						throw Broken();
				}
				if (Peek(text, at++) != ':' || length > text.Length - at)
					throw Broken();
				at += length;
				return new(text.Slice(at - length, length).ToArray(), null);
			default:
				int start = at;
				while (Peek(text, at) is var c && !IsSpace(c) && c is not ((byte)'(' or (byte)')' or (byte)'#' or (byte)'"'))
					at++;
				return at == start ? throw Broken() : new(text[start..at].ToArray(), null);
		}
	}

	static byte Unescape(ReadOnlySpan<byte> text, ref int at) => Peek(text, ++at) switch {
		(byte)'b' => (byte)'\b', (byte)'t' => (byte)'\t', (byte)'v' => (byte)'\v', (byte)'n' => (byte)'\n', (byte)'f' => (byte)'\f', (byte)'r' => (byte)'\r',
		(byte)'"' => (byte)'"', (byte)'\'' => (byte)'\'', (byte)'\\' => (byte)'\\',
		(byte)'x' => FromHex($"{(char)Peek(text, ++at)}{(char)Peek(text, ++at)}")[0],
		_ => throw Broken(),
	};

	static byte[] FromHex(string digits)
	{
		try {
			return Convert.FromHexString(digits);
		} catch (FormatException) {
			throw Broken();
		}
	}

	static byte Peek(ReadOnlySpan<byte> text, int at) => at < text.Length ? text[at] : throw Broken();
	static bool IsSpace(byte c) => c is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or (byte)'\v' or (byte)'\f';

	static void SkipSpace(ReadOnlySpan<byte> text, ref int at)
	{
		while (IsSpace(Peek(text, at)))
			at++;
	}

	static InvalidDataException Broken() => new("The key cannot be read.");
}
