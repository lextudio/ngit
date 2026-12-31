/*
 * Copyright (C) 2016, 2021 Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs;

using Sharpen;
using AnyLongObjectId = NGit.Lfs.Lib.AnyLongObjectId;
using Constants = NGit.Lfs.Lib.Constants;
using IO = NGit.Util.IO;
using LongObjectId = NGit.Lfs.Lib.LongObjectId;

/// <summary>Represents an LFS pointer file</summary>
public class LfsPointer : Comparable<LfsPointer> {
	/// <summary>The version of the LfsPointer file format</summary>
	[Sharpen.JavaName("VERSION")] public const string Version = "https://git-lfs.github.com/spec/v1";

	//$NON-NLS-1$
	/// <summary>The version of the LfsPointer file format using legacy URL</summary>
	[Sharpen.JavaName("VERSION_LEGACY")] public const string VersionLegacy = "https://hawser.github.com/spec/v1";

	//$NON-NLS-1$
	/// <summary>
	/// Don't inspect files that are larger than this threshold to avoid
	/// excessive reading. No pointer file should be larger than this.
	/// </summary>
	[Sharpen.JavaName("SIZE_THRESHOLD")] public const int SizeThreshold = 200;

	/// <summary>
	/// The name of the hash function as used in the pointer files. This will
	/// evaluate to "sha256"
	/// </summary>
	[Sharpen.JavaName("HASH_FUNCTION_NAME")] public static readonly string HashFunctionName = Constants.LongHashFunction.ToLowerCase(Locale.ROOT).Replace("-", "");

	//$NON-NLS-1$ //$NON-NLS-2$
	/// <summary>
	/// <see cref="LfsPointer.SizeThreshold"/> is too low; with lfs extensions a LFS pointer can
	/// be larger. But 8kB should be more than enough.
	/// </summary>
	[Sharpen.JavaName("FULL_SIZE_THRESHOLD")] internal const int FullSizeThreshold = 8 * 1024;

	private readonly AnyLongObjectId oid;

	private readonly long size;

	/// <summary>Constructor for LfsPointer.</summary>
	/// <param name="oid">the id of the content</param>
	/// <param name="size">the size of the content</param>
	public LfsPointer(AnyLongObjectId oid, long size) {
		this.oid = oid;
		this.size = size;
	}

	/// <summary>Getter for the field <c>oid</c>.</summary>
	/// <value>the id of the content</value>
	public virtual AnyLongObjectId Oid => oid;

	/// <summary>Getter for the field <c>size</c>.</summary>
	/// <value>the size of the content</value>
	public virtual long Size => size;

	/// <summary>Encode this object into the LFS format defined by <see cref="LfsPointer.Version"/></summary>
	/// <param name="out">
	/// the <c>java.io.OutputStream</c> into which the encoded data should be
	///            written
	/// </param>
	public virtual void Encode(OutputStream @out) {
		using (PrintStream ps = new PrintStream(@out, false, StandardCharsets.UTF_8))
		{
			ps.Print("version ");
			//$NON-NLS-1$
			ps.Print(Version + "\n");
			//$NON-NLS-1$
			ps.Print("oid " + HashFunctionName + ":");
			//$NON-NLS-1$ //$NON-NLS-2$
			ps.Print(oid.Name() + "\n");
			//$NON-NLS-1$
			ps.Print("size ");
			//$NON-NLS-1$
			ps.Print(size + "\n");
			//$NON-NLS-1$
		}
	}

	/// <summary>
	/// Try to parse the data provided by an InputStream to the format defined by
	/// <see cref="LfsPointer.Version"/>. If the given stream supports mark and reset as
	/// indicated by <c>InputStream.markSupported()</c>, its input position will
	/// be reset if the stream content is not actually a LFS pointer (i.e., when
	/// <c>null</c> is returned). If the stream content is an invalid LFS
	/// pointer or the given stream does not support mark/reset, the input
	/// position may not be reset.
	/// </summary>
	/// <param name="in">the <c>java.io.InputStream</c> from where to read the data</param>
	/// <returns>
	/// an <see cref="LfsPointer"/> or <c>null</c> if the
	///         stream was not parseable as LfsPointer
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static LfsPointer ParseLfsPointer(InputStream @in) {
		if (@in.MarkSupported()) {
			return Parse(@in);
		}
		// Fallback; note that while parse() resets its input stream, that won't
		// reset "in".
		return Parse(new BufferedInputStream(@in));
	}

	private static LfsPointer Parse(InputStream @in) {
		if (!@in.MarkSupported()) {
			// No translation; internal error
			throw new System.ArgumentException("LFS pointer parsing needs InputStream.markSupported() == true");
			//$NON-NLS-1$
		}
		// Try reading only a short block first.
		@in.Mark(SizeThreshold);
		byte[] preamble = new byte[SizeThreshold];
		int length = IO.ReadFully(@in, preamble, 0);
		if (length < preamble.Length || @in.Read() < 0) {
			// We have the whole file. Try to parse a pointer from it.
			using (BufferedReader r = new BufferedReader(new InputStreamReader(new ByteArrayInputStream(preamble, 0, length), StandardCharsets.UTF_8)))
			{
				LfsPointer ptr = Parse(r);
				if (ptr == null) {
					@in.Reset();
				}
				return ptr;
			}
		}
		// Longer than SIZE_THRESHOLD: expect "version" to be the first line.
		bool hasVersion = CheckVersion(preamble);
		@in.Reset();
		if (!hasVersion) {
			return null;
		}
		@in.Mark(FullSizeThreshold);
		byte[] fullPointer = new byte[FullSizeThreshold];
		length = IO.ReadFully(@in, fullPointer, 0);
		if (length == fullPointer.Length && @in.Read() >= 0) {
			@in.Reset();
			return null;
			// Too long.
		}
		using (BufferedReader r = new BufferedReader(new InputStreamReader(new ByteArrayInputStream(fullPointer, 0, length), StandardCharsets.UTF_8)))
		{
			LfsPointer ptr = Parse(r);
			if (ptr == null) {
				@in.Reset();
			}
			return ptr;
		}
	}

	private static LfsPointer Parse(BufferedReader r) {
		bool versionLine = false;
		LongObjectId id = null;
		long sz = -1;
		// This parsing is a bit too general if we go by the spec at
		// https://github.com/git-lfs/git-lfs/blob/master/docs/spec.md
		// Comment lines are not mentioned in the spec, the "version" line
		// MUST be the first, and keys are ordered alphabetically.
		for (string s = r.ReadLine(); s != null; s = r.ReadLine()) {
			if (s.StartsWithOrdinal("#") || s.Length == 0) {
				//$NON-NLS-1$
				continue;
			}
			else if (s.StartsWithOrdinal("version")) {
				//$NON-NLS-1$
				if (versionLine || !CheckVersionLine(s)) {
					return null;
					// Not a LFS pointer
				}
				versionLine = true;
			}
			else {
				try {
					if (s.StartsWithOrdinal("oid sha256:")) {
						//$NON-NLS-1$
						if (id != null) {
							return null;
							// Not a LFS pointer
						}
						id = LongObjectId.FromString(s.Substring(11).TrimAscii());
					}
					else if (s.StartsWithOrdinal("size")) {
						//$NON-NLS-1$
						if (sz > 0 || s.Length < 5 || s[4] != ' ') {
							return null;
							// Not a LFS pointer
						}
						sz = Long.ParseLong(s.Substring(5).TrimAscii());
					}
				}
				catch (System.Exception e) when (Sharpen.Throwables.IsRuntime(e)) {
					// We could not parse the line. If we have a version
					// already, this is a corrupt LFS pointer. Otherwise it
					// is just not an LFS pointer.
					if (versionLine) {
						throw e;
					}
					return null;
				}
			}
			if (versionLine && id != null && sz > -1) {
				return new LfsPointer(id, sz);
			}
		}
		return null;
	}

	private static bool CheckVersion(byte[] data) {
		// According to the spec at
		// https://github.com/git-lfs/git-lfs/blob/master/docs/spec.md
		// it MUST always be the first line.
		try {
			using (BufferedReader r = new BufferedReader(new InputStreamReader(new ByteArrayInputStream(data), StandardCharsets.UTF_8)))
			{
				string s = r.ReadLine();
				if (s != null && s.StartsWithOrdinal("version")) {
					//$NON-NLS-1$
					return CheckVersionLine(s);
				}
			}
		}
		catch (System.IO.IOException e) {
			// Doesn't occur, we're reading from a byte array!
		}
		return false;
	}

	private static bool CheckVersionLine(string s) {
		if (s.Length < 8 || s[7] != ' ') {
			return false;
			// Not a valid LFS pointer version line
		}
		string rest = s.Substring(8).TrimAscii();
		return Version.Equals(rest) || VersionLegacy.Equals(rest);
	}

	public override string ToString() {
		return "LfsPointer: oid=" + oid.Name() + ", size=" + size;
	}

	public virtual int CompareTo(LfsPointer o) {
		int x = Oid.CompareTo(o.Oid);
		if (x != 0) {
			return x;
		}
		return Long.Compare(Size, o.Size);
	}

	public override int GetHashCode() {
		return Objects.Hash(Oid) * 31 + Long.HashCode(Size);
	}

	public override bool Equals(object obj) {
		if ((object)this == (object)obj) {
			return true;
		}
		if (!(obj is LfsPointer)) {
			return false;
		}
		LfsPointer other = (LfsPointer)obj;
		return Objects.Equals(Oid, other.Oid) && Size == other.Size;
	}
}
