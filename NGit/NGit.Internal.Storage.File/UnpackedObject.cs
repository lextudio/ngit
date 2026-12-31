/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using IO = NGit.Util.IO;
using InflaterCache = NGit.InflaterCache;
using JGitText = NGit.Internal.JGitText;
using LargeObjectException = NGit.Errors.LargeObjectException;
using MutableInteger = NGit.Util.MutableInteger;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectStream = NGit.ObjectStream;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Loose object loader. This class loads an object not stored in a pack.</summary>
public class UnpackedObject {
	[Sharpen.JavaName("BUFFER_SIZE")] private const int BufferSize = 8192;

	/// <summary>Parse an object from the unpacked object format.</summary>
	/// <param name="raw">complete contents of the compressed object.</param>
	/// <param name="id">
	/// expected ObjectId of the object, used only for error reporting
	///            in exceptions.
	/// </param>
	/// <returns>loader to read the inflated contents.</returns>
	/// <exception cref="System.IO.IOException">the object cannot be parsed.</exception>
	public static ObjectLoader Parse(byte[] raw, AnyObjectId id) {
		using (WindowCursor wc = new WindowCursor(null))
		{
			return Open(new ByteArrayInputStream(raw), null, id, wc);
		}
	}

	internal static ObjectLoader Open(InputStream @in, File path, AnyObjectId id, WindowCursor wc) {
		try {
			@in = Buffer(@in);
			@in.Mark(20);
			byte[] hdr = new byte[64];
			IO.ReadFully(@in, hdr, 0, 2);
			if (IsStandardFormat(hdr)) {
				@in.Reset();
				Inflater inf = wc.Inflater();
				InputStream zIn = Inflate(@in, inf);
				int avail = ReadSome(zIn, hdr, 0, 64);
				if (avail < 5) {
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectNoHeader);
				}
				MutableInteger p = new MutableInteger();
				int type = Constants.DecodeTypeString(id, hdr, unchecked((byte)(' ')), p);
				long size = RawParseUtils.ParseLongBase10(hdr, p.value, p);
				if (size < 0) {
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectNegativeSize);
				}
				if (hdr[p.value++] != 0) {
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectGarbageAfterSize);
				}
				if (path == null && Integer.MAX_VALUE < size) {
					LargeObjectException.ExceedsByteArrayLimit e;
					e = new LargeObjectException.ExceedsByteArrayLimit();
					e.SetObjectId(id);
					throw e;
				}
				if (size < wc.StreamFileThreshold || path == null) {
					byte[] data = new byte[(int)size];
					int n = avail - p.value;
					if (n > 0) {
						JavaSystem.Arraycopy(hdr, p.value, data, 0, n);
					}
					IO.ReadFully(zIn, data, n, data.Length - n);
					CheckValidEndOfStream(@in, inf, id, hdr);
					return new ObjectLoader.SmallObject(type, data);
				}
				return new UnpackedObject.LargeObject(type, size, path, id, wc.db);
			}
			ReadSome(@in, hdr, 2, 18);
			int c = hdr[0] & 0xff;
			int type_1 = (c >> 4) & 7;
			long size_1 = c & 15;
			int shift = 4;
			int p_1 = 1;
			while ((c & 0x80) != 0) {
				c = hdr[p_1++] & 0xff;
				size_1 += ((long)(c & 0x7f)) << shift;
				shift += 7;
			}
			switch (type_1) {
			case Constants.ObjCommit:
			case Constants.ObjTree:
			case Constants.ObjBlob:
			case Constants.ObjTag:
				// Acceptable types for a loose object.
				break;
			default:
				throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
			}
			if (path == null && Integer.MAX_VALUE < size_1) {
				LargeObjectException.ExceedsByteArrayLimit e;
				e = new LargeObjectException.ExceedsByteArrayLimit();
				e.SetObjectId(id);
				throw e;
			}
			if (size_1 < wc.StreamFileThreshold || path == null) {
				@in.Reset();
				IO.SkipFully(@in, p_1);
				Inflater inf = wc.Inflater();
				InputStream zIn = Inflate(@in, inf);
				byte[] data = new byte[(int)size_1];
				IO.ReadFully(zIn, data, 0, data.Length);
				CheckValidEndOfStream(@in, inf, id, hdr);
				return new ObjectLoader.SmallObject(type_1, data);
			}
			return new UnpackedObject.LargeObject(type_1, size_1, path, id, wc.db);
		}
		catch (ZipException badStream) {
			CorruptObjectException coe = new CorruptObjectException(id, JGitText.Get().corruptObjectBadStream);
			coe.InitCause(badStream);
			throw coe;
		}
	}

	internal static long GetSize(InputStream @in, AnyObjectId id, WindowCursor wc) {
		try {
			@in = Buffer(@in);
			@in.Mark(20);
			byte[] hdr = new byte[64];
			IO.ReadFully(@in, hdr, 0, 2);
			if (IsStandardFormat(hdr)) {
				@in.Reset();
				Inflater inf = wc.Inflater();
				InputStream zIn = Inflate(@in, inf);
				int avail = ReadSome(zIn, hdr, 0, 64);
				if (avail < 5) {
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectNoHeader);
				}
				MutableInteger p = new MutableInteger();
				Constants.DecodeTypeString(id, hdr, unchecked((byte)(' ')), p);
				long size = RawParseUtils.ParseLongBase10(hdr, p.value, p);
				if (size < 0) {
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectNegativeSize);
				}
				return size;
			}
			ReadSome(@in, hdr, 2, 18);
			int c = hdr[0] & 0xff;
			long size_1 = c & 15;
			int shift = 4;
			int p_1 = 1;
			while ((c & 0x80) != 0) {
				c = hdr[p_1++] & 0xff;
				size_1 += ((long)(c & 0x7f)) << shift;
				shift += 7;
			}
			return size_1;
		}
		catch (ZipException badStream) {
			CorruptObjectException coe = new CorruptObjectException(id, JGitText.Get().corruptObjectBadStream);
			coe.InitCause(badStream);
			throw coe;
		}
	}

	internal static void CheckValidEndOfStream(InputStream @in, Inflater inf, AnyObjectId id, byte[] buf) {
		for (; ; ) {
			int r;
			try {
				r = inf.Inflate(buf);
			}
			catch (DataFormatException e) {
				CorruptObjectException coe = new CorruptObjectException(id, JGitText.Get().corruptObjectBadStream);
				coe.InitCause(e);
				throw coe;
			}
			if (r != 0) {
				throw new CorruptObjectException(id, JGitText.Get().corruptObjectIncorrectLength);
			}
			if (inf.Finished()) {
				if (inf.GetRemaining() != 0 || @in.Read() != -1) {
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectBadStream);
				}
				break;
			}
			if (!inf.NeedsInput()) {
				throw new CorruptObjectException(id, JGitText.Get().corruptObjectBadStream);
			}
			r = @in.Read(buf);
			if (r <= 0) {
				throw new CorruptObjectException(id, JGitText.Get().corruptObjectBadStream);
			}
			inf.SetInput(buf, 0, r);
		}
	}

	internal static bool IsStandardFormat(byte[] hdr) {
		/*
		 * We must determine if the buffer contains the standard
		 * zlib-deflated stream or the experimental format based
		 * on the in-pack object format. Compare the header byte
		 * for each format:
		 *
		 * RFC1950 zlib w/ deflate : 0www1000 : 0 <= www <= 7
		 * Experimental pack-based : Stttssss : ttt = 1,2,3,4
		 *
		 * If bit 7 is clear and bits 0-3 equal 8, the buffer MUST be
		 * in standard loose-object format, UNLESS it is a Git-pack
		 * format object *exactly* 8 bytes in size when inflated.
		 *
		 * However, RFC1950 also specifies that the 1st 16-bit word
		 * must be divisible by 31 - this checksum tells us our buffer
		 * is in the standard format, giving a false positive only if
		 * the 1st word of the Git-pack format object happens to be
		 * divisible by 31, ie:
		 *      ((byte0 * 256) + byte1) % 31 = 0
		 *   =>        0ttt10000www1000 % 31 = 0
		 *
		 * As it happens, this case can only arise for www=3 & ttt=1
		 * - ie, a Commit object, which would have to be 8 bytes in
		 * size. As no Commit can be that small, we find that the
		 * combination of these two criteria (bitmask & checksum)
		 * can always correctly determine the buffer format.
		 */
		int fb = hdr[0] & 0xff;
		return (fb & 0x8f) == 0x08 && (((fb << 8) | (hdr[1] & 0xff)) % 31) == 0;
	}

	internal sealed class InflaterInputStream_1 : InflaterInputStream {
		internal InflaterInputStream_1(long val_size, ObjectId val_id, InputStream base0_, Inflater base1_) : base(base0_, base1_) {
			this.val_size = val_size;
			this.val_id = val_id;
			Init_();
		}

		internal long remaining;

		public override int Read(byte[] b, int off, int cnt) {
			try {
				int r = base.Read(b, off, cnt);
				if (r > 0) {
					remaining -= r;
				}
				return r;
			}
			catch (ZipException badStream) {
				CorruptObjectException coe = new CorruptObjectException(val_id, JGitText.Get().corruptObjectBadStream);
				coe.InitCause(badStream);
				throw coe;
			}
		}

		public override void Close() {
			try {
				if (remaining <= 0) {
					UnpackedObject.CheckValidEndOfStream(@in, inf, val_id, new byte[64]);
				}
			}
			finally {
				InflaterCache.Release(inf);
				base.Close();
			}
		}

		private void Init_() {
			remaining = val_size;
		}

		internal readonly long val_size;

		internal readonly ObjectId val_id;
	}

	internal static InputStream Inflate(InputStream @in, long size, ObjectId id) {
		Inflater inf = InflaterCache.Get();
		return new InflaterInputStream_1(size, id, @in, inf);
	}

	private static InflaterInputStream Inflate(InputStream @in, Inflater inf) {
		return new InflaterInputStream(@in, inf, BufferSize);
	}

	internal static BufferedInputStream Buffer(InputStream @in) {
		return new BufferedInputStream(@in, BufferSize);
	}

	internal static int ReadSome(InputStream @in, byte[] hdr, int off, int cnt) {
		int avail = 0;
		while (0 < cnt) {
			int n = @in.Read(hdr, off, cnt);
			if (n < 0) {
				break;
			}
			avail += n;
			off += n;
			cnt -= n;
		}
		return avail;
	}

	internal sealed class LargeObject : ObjectLoader {
		internal readonly int type;

		internal readonly long size;

		internal readonly File path;

		internal readonly ObjectId id;

		internal readonly FileObjectDatabase source;

		internal LargeObject(int type, long size, File path, AnyObjectId id, FileObjectDatabase db) {
			this.type = type;
			this.size = size;
			this.path = path;
			this.id = id.Copy();
			this.source = db;
		}

		public override int Type => type;

		public override long Size => size;

		public override bool IsLarge => true;

		public override byte[] CachedBytes {
			get {
				throw new LargeObjectException(id);
			}
		}

		public override ObjectStream OpenStream() {
			InputStream @in;
			try {
				@in = UnpackedObject.Buffer(new FileInputStream(path));
			}
			catch (System.IO.FileNotFoundException gone) {
				if (path.Exists()) {
					throw gone;
				}
				// If the loose file no longer exists, it may have been
				// moved into a pack file in the mean time. Try again
				// to locate the object.
				//
				return source.Open(id, type).OpenStream();
			}
			bool ok = false;
			try {
				byte[] hdr = new byte[64];
				@in.Mark(20);
				IO.ReadFully(@in, hdr, 0, 2);
				if (UnpackedObject.IsStandardFormat(hdr)) {
					@in.Reset();
					@in = UnpackedObject.Buffer(UnpackedObject.Inflate(@in, size, id));
					while (0 < @in.Read()) {
						continue;
					}
				}
				else {
					UnpackedObject.ReadSome(@in, hdr, 2, 18);
					int c = hdr[0] & 0xff;
					int p = 1;
					while ((c & 0x80) != 0) {
						c = hdr[p++] & 0xff;
					}
					@in.Reset();
					IO.SkipFully(@in, p);
					@in = UnpackedObject.Buffer(UnpackedObject.Inflate(@in, size, id));
				}
				ok = true;
				return new ObjectStream.Filter(type, size, @in);
			}
			finally {
				if (!ok) {
					@in.Close();
				}
			}
		}
	}
}
