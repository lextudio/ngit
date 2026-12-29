/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/*
 * Stream of data coming from an object loaded by {@link org.eclipse.jgit.lib.ObjectLoader}.
 */
public abstract class ObjectStream : InputStream {
	/*
	 * Get Git object type, see {@link Constants}.
	 *
	 * @return Git object type, see {@link Constants}.
	 */
	public abstract int GetType();

	/*
	 * Get total size of object in bytes
	 *
	 * @return total size of object in bytes
	 */
	public abstract long GetSize();

	/*
	 * Simple stream around the cached byte array created by a loader.
	 * <p>
	 * ObjectLoader implementations can use this stream type when the object's
	 * content is small enough to be accessed as a single byte array, but the
	 * application has still requested it in stream format.
	 */
	public class SmallStream : ObjectStream {
		internal readonly int type;

		internal readonly byte[] data;

		internal int ptr;

		internal int mark;

		/*
		 * Create the stream from an existing loader's cached bytes.
		 *
		 * @param loader
		 *            the loader.
		 */
		public SmallStream(ObjectLoader loader) : this(loader.GetType(), loader.GetCachedBytes()) {
		}

		/*
		 * Create the stream from an existing byte array and type.
		 *
		 *@param type
		 *            the type constant for the object.
		 *@param data
		 *            the fully inflated content of the object.
		 */
		public SmallStream(int type, byte[] data) {
			this.type = type;
			this.data = data;
		}

		public override int GetType() {
			return type;
		}

		public override long GetSize() {
			return data.Length;
		}

		public override int Available() {
			return data.Length - ptr;
		}

		public override long Skip(long n) {
			int s = (int)JavaMath.Min(Available(), JavaMath.Max(0, n));
			ptr += s;
			return s;
		}

		public override int Read() {
			if (ptr == data.Length) {
				return -1;
			}
			return data[ptr++] & 0xff;
		}

		public override int Read(byte[] b, int off, int len) {
			if (ptr == data.Length) {
				return -1;
			}
			int n = JavaMath.Min(Available(), len);
			JavaSystem.Arraycopy(data, ptr, b, off, n);
			ptr += n;
			return n;
		}

		public override bool MarkSupported() {
			return true;
		}

		public override void Mark(int readlimit) {
			mark = ptr;
		}

		public override void Reset() {
			ptr = mark;
		}
	}

	/*
	 * Simple filter stream around another stream.
	 * <p>
	 * ObjectLoader implementations can use this stream type when the object's
	 * content is available from a standard InputStream.
	 */
	public class Filter : ObjectStream {
		internal readonly int type;

		internal readonly long size;

		internal readonly InputStream @in;

		/*
		 * Create a filter stream for an object.
		 *
		 * @param type
		 *            the type of the object.
		 * @param size
		 *            total size of the object, in bytes.
		 * @param in
		 *            stream the object's raw data is available from. This
		 *            stream should be buffered with some reasonable amount of
		 *            buffering.
		 */
		public Filter(int type, long size, InputStream @in) {
			this.type = type;
			this.size = size;
			this.@in = @in;
		}

		public override int GetType() {
			return type;
		}

		public override long GetSize() {
			return size;
		}

		public override int Available() {
			return @in.Available();
		}

		public override long Skip(long n) {
			return @in.Skip(n);
		}

		public override int Read() {
			return @in.Read();
		}

		public override int Read(byte[] b, int off, int len) {
			return @in.Read(b, off, len);
		}

		public override bool MarkSupported() {
			return @in.MarkSupported();
		}

		public override void Mark(int readlimit) {
			@in.Mark(readlimit);
		}

		public override void Reset() {
			@in.Reset();
		}

		public override void Close() {
			@in.Close();
		}
	}
}
