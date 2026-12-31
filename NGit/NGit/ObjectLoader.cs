/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2008, Jonas Fonseca <fonseca@diku.dk>
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using IO = NGit.Util.IO;
using LargeObjectException = NGit.Errors.LargeObjectException;
using MissingObjectException = NGit.Errors.MissingObjectException;

/// <summary>
/// Base class for a set of loaders for different representations of Git objects.
/// New loaders are constructed for every object.
/// </summary>
public abstract class ObjectLoader {
	/// <summary>Get Git in pack object type</summary>
	/// <value>
	/// Git in pack object type, see
	///         <see cref="Constants"/>.
	/// </value>
	public abstract int Type { get; }

	/// <summary>Get size of object in bytes</summary>
	/// <value>size of object in bytes</value>
	public abstract long Size { get; }

	/// <summary>Whether this object is too large to obtain as a byte array.</summary>
	/// <value>
	/// true if this object is too large to obtain as a byte array.
	///         Objects over a certain threshold should be accessed only by their
	///         <see cref="ObjectLoader.OpenStream"/> to prevent overflowing the JVM heap.
	/// </value>
	public virtual bool IsLarge {
		get {
			try {
				_ = CachedBytes;
				return false;
			}
			catch (LargeObjectException tooBig) {
				return true;
			}
		}
	}

	/// <summary>Obtain a copy of the bytes of this object.</summary>
	/// <value>the bytes of this object.</value>
	/// <exception cref="LargeObjectException">
	/// if the object won't fit into a byte array, because
	///             <see cref="ObjectLoader.IsLarge"/> returns true. Callers should use
	///             <see cref="ObjectLoader.OpenStream"/> instead to access the contents.
	/// </exception>
	/// <remarks>
	/// Unlike <see cref="ObjectLoader.CachedBytes"/> this method returns an array that might
	/// be modified by the caller.
	/// </remarks>
	public byte[] Bytes => CloneArray(CachedBytes);

	/// <summary>
	/// Obtain a copy of the bytes of this object.
	///
	/// If the object size is less than or equal to <c>sizeLimit</c> this method
	/// will provide it as a byte array, even if <see cref="ObjectLoader.IsLarge"/> is true. This
	/// utility is useful for application code that absolutely must have the
	/// object as a single contiguous byte array in memory.
	///
	/// Unlike <see cref="ObjectLoader.GetCachedBytes"/> this method returns an array that
	/// might be modified by the caller.
	/// </summary>
	/// <param name="sizeLimit">
	/// maximum number of bytes to return. If the object is larger
	///            than this limit,
	///            <see cref="LargeObjectException"/> will be
	///            thrown.
	/// </param>
	/// <returns>the bytes of this object.</returns>
	/// <exception cref="LargeObjectException">
	/// if the object is bigger than <c>sizeLimit</c>, or if
	///             <c>java.lang.OutOfMemoryError</c> occurs during allocation
	///             of the result array. Callers should use <see cref="ObjectLoader.OpenStream"/>
	///             instead to access the contents.
	/// </exception>
	/// <exception cref="MissingObjectException">the object is large, and it no longer exists.</exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	public byte[] GetBytes(int sizeLimit) {
		byte[] cached = GetCachedBytes(sizeLimit);
		try {
			return CloneArray(cached);
		}
		catch (System.OutOfMemoryException tooBig) {
			throw new LargeObjectException.OutOfMemory(tooBig);
		}
	}

	/// <summary>Obtain a reference to the (possibly cached) bytes of this object.</summary>
	/// <value>the cached bytes of this object. Do not modify it.</value>
	/// <exception cref="LargeObjectException">
	/// if the object won't fit into a byte array, because
	///             <see cref="ObjectLoader.IsLarge"/> returns true. Callers should use
	///             <see cref="ObjectLoader.OpenStream"/> instead to access the contents.
	/// </exception>
	/// <remarks>
	/// This method offers direct access to the internal caches, potentially
	/// saving on data copies between the internal cache and higher level code.
	/// Callers who receive this reference must not modify its contents.
	/// Changes (if made) will affect the cache but not the repository itself.
	/// </remarks>
	public abstract byte[] CachedBytes { get; }

	/// <summary>
	/// Obtain a reference to the (possibly cached) bytes of this object.
	///
	/// If the object size is less than or equal to <c>sizeLimit</c> this method
	/// will provide it as a byte array, even if <see cref="ObjectLoader.IsLarge"/> is true. This
	/// utility is useful for application code that absolutely must have the
	/// object as a single contiguous byte array in memory.
	///
	/// This method offers direct access to the internal caches, potentially
	/// saving on data copies between the internal cache and higher level code.
	/// Callers who receive this reference must not modify its contents.
	/// Changes (if made) will affect the cache but not the repository itself.
	/// </summary>
	/// <param name="sizeLimit">
	/// maximum number of bytes to return. If the object size is
	///            larger than this limit and <see cref="ObjectLoader.IsLarge"/> is true,
	///            <see cref="LargeObjectException"/> will be
	///            thrown.
	/// </param>
	/// <returns>the cached bytes of this object. Do not modify it.</returns>
	/// <exception cref="LargeObjectException">
	/// if the object is bigger than <c>sizeLimit</c>, or if
	///             <c>java.lang.OutOfMemoryError</c> occurs during allocation
	///             of the result array. Callers should use <see cref="ObjectLoader.OpenStream"/>
	///             instead to access the contents.
	/// </exception>
	/// <exception cref="MissingObjectException">the object is large, and it no longer exists.</exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	public virtual byte[] GetCachedBytes(int sizeLimit) {
		if (!IsLarge) {
			return CachedBytes;
		}
		using (ObjectStream @in = OpenStream())
		{
			long sz = @in.Size;
			if (sizeLimit < sz) {
				throw new LargeObjectException.ExceedsLimit(sizeLimit, sz);
			}
			if (Integer.MAX_VALUE < sz) {
				throw new LargeObjectException.ExceedsByteArrayLimit();
			}
			byte[] buf;
			try {
				buf = new byte[(int)sz];
			}
			catch (System.OutOfMemoryException notEnoughHeap) {
				throw new LargeObjectException.OutOfMemory(notEnoughHeap);
			}
			IO.ReadFully(@in, buf, 0, buf.Length);
			return buf;
		}
	}

	/// <summary>Obtain an input stream to read this object's data.</summary>
	/// <returns>
	/// a stream of this object's data. Caller must close the stream when
	///         through with it. The returned stream is buffered with a
	///         reasonable buffer size.
	/// </returns>
	/// <exception cref="MissingObjectException">the object no longer exists.</exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	public abstract ObjectStream OpenStream();

	/// <summary>Copy this object to the output stream.</summary>
	/// <param name="out">
	/// stream to receive the complete copy of this object's data.
	///            Caller is responsible for flushing or closing this stream
	///            after this method returns.
	/// </param>
	/// <exception cref="MissingObjectException">the object no longer exists.</exception>
	/// <exception cref="System.IO.IOException">
	/// the object store cannot be accessed, or the stream cannot be
	///             written to.
	/// </exception>
	/// <remarks>
	/// <para>
	/// For some object store implementations, this method may be more efficient
	/// than reading from <see cref="ObjectLoader.OpenStream"/> into a temporary byte array, then
	/// writing to the destination stream.
	/// </para><para>
	/// The default implementation of this method is to copy with a temporary
	/// byte array for large objects, or to pass through the cached byte array
	/// for small objects.</para>
	/// </remarks>
	public virtual void CopyTo(OutputStream @out) {
		if (IsLarge) {
			using (ObjectStream @in = OpenStream())
			{
				long sz = @in.Size;
				byte[] tmp = new byte[8192];
				long copied = 0;
				while (copied < sz) {
					int n = @in.Read(tmp);
					if (n < 0) {
						throw new System.IO.EndOfStreamException();
					}
					@out.Write(tmp, 0, n);
					copied += n;
				}
				if (0 <= @in.Read()) {
					throw new System.IO.EndOfStreamException();
				}
			}
		}
		else {
			@out.Write(CachedBytes);
		}
	}

	private static byte[] CloneArray(byte[] data) {
		byte[] copy = new byte[data.Length];
		JavaSystem.Arraycopy(data, 0, copy, 0, data.Length);
		return copy;
	}

	/// <summary>Simple loader around the cached byte array.</summary>
	/// <remarks>
	/// ObjectReader implementations can use this stream type when the object's
	/// content is small enough to be accessed as a single byte array.
	/// </remarks>
	public class SmallObject : ObjectLoader {
		internal readonly int type;

		internal readonly byte[] data;

		/// <summary>Construct a small object loader.</summary>
		/// <param name="type">type of the object.</param>
		/// <param name="data">
		/// the object's data array. This array will be returned as-is
		///            for the <see cref="ObjectLoader.SmallObject.CachedBytes"/> method.
		/// </param>
		public SmallObject(int type, byte[] data) {
			this.type = type;
			this.data = data;
		}

		public override int Type => type;

		public override long Size => CachedBytes.Length;

		public override bool IsLarge => false;

		public override byte[] CachedBytes => data;

		public override ObjectStream OpenStream() {
			return new ObjectStream.SmallStream(this);
		}
	}

	/// <summary>Wraps a delegate ObjectLoader.</summary>
	public abstract class Filter : ObjectLoader {
		/// <summary>Get delegate ObjectLoader to handle all processing.</summary>
		/// <returns>delegate ObjectLoader to handle all processing.</returns>
		protected internal abstract ObjectLoader Delegate();

		public override int Type => Delegate().Type;

		public override long Size => Delegate().Size;

		public override bool IsLarge => Delegate().IsLarge;

		public override byte[] CachedBytes => Delegate().CachedBytes;

		public override ObjectStream OpenStream() {
			return Delegate().OpenStream();
		}
	}
}
