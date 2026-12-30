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

/*
 * Represents an LFS pointer file
 *
 * @since 4.6
 */
public class LfsPointer : Comparable<LfsPointer> {
	/*
	 * The version of the LfsPointer file format
	 */
	public const string VERSION = "https://git-lfs.github.com/spec/v1";

	//$NON-NLS-1$
	/*
	 * The version of the LfsPointer file format using legacy URL
	 * @since 4.7
	 */
	public const string VERSION_LEGACY = "https://hawser.github.com/spec/v1";

	//$NON-NLS-1$
	/*
	 * Don't inspect files that are larger than this threshold to avoid
	 * excessive reading. No pointer file should be larger than this.
	 * @since 4.11
	 */
	public const int SIZE_THRESHOLD = 200;

	/*
	 * The name of the hash function as used in the pointer files. This will
	 * evaluate to "sha256"
	 */
	public static readonly string HASH_FUNCTION_NAME = Constants.LONG_HASH_FUNCTION.ToLowerCase(Locale.ROOT).Replace("-", "");

	//$NON-NLS-1$ //$NON-NLS-2$
	/*
	 * {@link #SIZE_THRESHOLD} is too low; with lfs extensions a LFS pointer can
	 * be larger. But 8kB should be more than enough.
	 */
	internal const int FULL_SIZE_THRESHOLD = 8 * 1024;

	private readonly AnyLongObjectId oid;

	private readonly long size;

	/*
	 * <p>Constructor for LfsPointer.</p>
	 *
	 * @param oid
	 *            the id of the content
	 * @param size
	 *            the size of the content
	 */
	public LfsPointer(AnyLongObjectId oid, long size) {
		this.oid = oid;
		this.size = size;
	}

	/*
	 * <p>Getter for the field <code>oid</code>.</p>
	 *
	 * @return the id of the content
	 */
	public virtual AnyLongObjectId GetOid() {
		return oid;
	}

	/*
	 * <p>Getter for the field <code>size</code>.</p>
	 *
	 * @return the size of the content
	 */
	public virtual long GetSize() {
		return size;
	}

	/*
	 * Encode this object into the LFS format defined by {@link #VERSION}
	 *
	 * @param out
	 *            the {@link java.io.OutputStream} into which the encoded data should be
	 *            written
	 */
	public virtual void Encode(OutputStream @out) {
		using (PrintStream ps = new PrintStream(@out, false, StandardCharsets.UTF_8))
		{
			ps.Print("version ");
			//$NON-NLS-1$
			ps.Print(VERSION + "\n");
			//$NON-NLS-1$
			ps.Print("oid " + HASH_FUNCTION_NAME + ":");
			//$NON-NLS-1$ //$NON-NLS-2$
			ps.Print(oid.Name() + "\n");
			//$NON-NLS-1$
			ps.Print("size ");
			//$NON-NLS-1$
			ps.Print(size + "\n");
			//$NON-NLS-1$
		}
	}

	/*
	 * Try to parse the data provided by an InputStream to the format defined by
	 * {@link #VERSION}. If the given stream supports mark and reset as
	 * indicated by {@link InputStream#markSupported()}, its input position will
	 * be reset if the stream content is not actually a LFS pointer (i.e., when
	 * {@code null} is returned). If the stream content is an invalid LFS
	 * pointer or the given stream does not support mark/reset, the input
	 * position may not be reset.
	 *
	 * @param in
	 *            the {@link java.io.InputStream} from where to read the data
	 * @return an {@link org.eclipse.jgit.lfs.LfsPointer} or {@code null} if the
	 *         stream was not parseable as LfsPointer
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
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
		@in.Mark(SIZE_THRESHOLD);
		byte[] preamble = new byte[SIZE_THRESHOLD];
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
		@in.Mark(FULL_SIZE_THRESHOLD);
		byte[] fullPointer = new byte[FULL_SIZE_THRESHOLD];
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
		return VERSION.Equals(rest) || VERSION_LEGACY.Equals(rest);
	}

	public override string ToString() {
		return "LfsPointer: oid=" + oid.Name() + ", size=" + size;
	}

	/*
	 * @since 4.11
	 */
	public virtual int CompareTo(LfsPointer o) {
		int x = GetOid().CompareTo(o.GetOid());
		if (x != 0) {
			return x;
		}
		return Long.Compare(GetSize(), o.GetSize());
	}

	public override int GetHashCode() {
		return Objects.Hash(GetOid()) * 31 + Long.HashCode(GetSize());
	}

	public override bool Equals(object obj) {
		if ((object)this == (object)obj) {
			return true;
		}
		if (!(obj is LfsPointer)) {
			return false;
		}
		LfsPointer other = (LfsPointer)obj;
		return Objects.Equals(GetOid(), other.GetOid()) && GetSize() == other.GetSize();
	}
}
