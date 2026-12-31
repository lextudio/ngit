/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2010, Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using PackParser = NGit.Transport.PackParser;
using SHA1 = NGit.Util.Sha1.SHA1;

/// <summary>Inserts objects into an existing <c>ObjectDatabase</c>.</summary>
/// <remarks>
/// <para>
/// An inserter is not thread-safe. Individual threads should each obtain their
/// own unique inserter instance, or must arrange for locking at a higher level
/// to ensure the inserter is in use by no more than one thread at a time.
/// </para><para>
/// Objects written by an inserter may not be immediately visible for reading
/// after the insert method completes. Callers must invoke either
/// <c>close()</c> or <see cref="ObjectInserter.Flush"/> prior to updating references or
/// otherwise making the returned ObjectIds visible to other code.</para>
/// </remarks>
public abstract class ObjectInserter : AutoCloseable {
	/// <summary>An inserter that can be used for formatting and id generation only.</summary>
	public class Formatter : ObjectInserter {
		public override ObjectId Insert(int objectType, long length, InputStream @in) {
			throw new System.NotSupportedException();
		}

		public override PackParser NewPackParser(InputStream @in) {
			throw new System.NotSupportedException();
		}

		public override ObjectReader NewReader() {
			throw new System.NotSupportedException();
		}

		public override void Flush() {
			// Do nothing.
		}

		public override void Close() {
			// Do nothing.
		}
	}

	/// <summary>Wraps a delegate ObjectInserter.</summary>
	public abstract class Filter : ObjectInserter {
		/// <summary>Get delegate ObjectInserter to handle all processing</summary>
		/// <returns>delegate ObjectInserter to handle all processing.</returns>
		protected internal abstract ObjectInserter Delegate();

		protected internal override byte[] Buffer() {
			return Delegate().Buffer();
		}

		public override ObjectId IdFor(int type, byte[] data) {
			return Delegate().IdFor(type, data);
		}

		public override ObjectId IdFor(int type, byte[] data, int off, int len) {
			return Delegate().IdFor(type, data, off, len);
		}

		public override ObjectId IdFor(int objectType, long length, InputStream @in) {
			return Delegate().IdFor(objectType, length, @in);
		}

		public override ObjectId IdFor(TreeFormatter formatter) {
			return Delegate().IdFor(formatter);
		}

		public override ObjectId Insert(int type, byte[] data) {
			return Delegate().Insert(type, data);
		}

		public override ObjectId Insert(int type, byte[] data, int off, int len) {
			return Delegate().Insert(type, data, off, len);
		}

		public override ObjectId Insert(int objectType, long length, InputStream @in) {
			return Delegate().Insert(objectType, length, @in);
		}

		public override PackParser NewPackParser(InputStream @in) {
			return Delegate().NewPackParser(@in);
		}

		internal sealed class Filter_1 : ObjectReader.Filter {
			internal Filter_1(ObjectInserter.Filter outer_, ObjectReader val_dr) {
				this.outer_ = outer_;
				this.val_dr = val_dr;
			}

			protected internal override ObjectReader Delegate() {
				return val_dr;
			}

			public override ObjectInserter CreatedFromInserter => this.outer_;

			internal readonly ObjectReader val_dr;

			internal readonly ObjectInserter.Filter outer_;
		}

		public override ObjectReader NewReader() {
			ObjectReader dr = Delegate().NewReader();
			return new Filter_1(this, dr);
		}

		public override void Flush() {
			Delegate().Flush();
		}

		public override void Close() {
			Delegate().Close();
		}
	}

	private readonly SHA1 hasher = SHA1.NewInstance();

	/// <summary>Temporary working buffer for streaming data through.</summary>
	private byte[] tempBuffer;

	/// <summary>Create a new inserter for a database.</summary>
	protected internal ObjectInserter() {
	}

	/// <summary>Obtain a temporary buffer for use by the ObjectInserter or its subclass.</summary>
	/// <returns>a temporary byte array for use by the caller.</returns>
	/// <remarks>
	/// <para>
	/// This buffer is supplied by the ObjectInserter base class to itself and
	/// its subclasses for the purposes of pulling data from a supplied
	/// InputStream, passing it through a Deflater, or formatting the canonical
	/// format of a small object like a small tree or commit.
	/// </para><para>
	/// This buffer IS NOT for translation such as auto-CRLF or content
	/// filtering and must not be used for such purposes.
	/// </para><para>
	/// The returned buffer is small, around a few KiBs, and the size may change
	/// between versions of JGit. Callers using this buffer must always check the
	/// length of the returned array to ascertain how much space was provided.
	/// </para><para>
	/// There is a single buffer for each ObjectInserter, repeated calls to this
	/// method will (usually) always return the same buffer. If the caller needs
	/// more than one buffer, or needs a buffer of a larger size, it must manage
	/// that buffer on its own.
	/// </para><para>
	/// The buffer is usually on first demand for a buffer.</para>
	/// </remarks>
	protected internal virtual byte[] Buffer() {
		byte[] b = tempBuffer;
		if (b == null) {
			tempBuffer = b = new byte[8192];
		}
		return b;
	}

	/// <summary>Compute digest to help compute an ObjectId</summary>
	/// <returns>digest to help compute an ObjectId</returns>
	protected internal virtual SHA1 Digest() {
		return hasher.Reset();
	}

	/// <summary>Compute the name of an object, without inserting it.</summary>
	/// <param name="type">type code of the object to store.</param>
	/// <param name="data">complete content of the object.</param>
	/// <returns>the name of the object.</returns>
	public virtual ObjectId IdFor(int type, byte[] data) {
		return IdFor(type, data, 0, data.Length);
	}

	/// <summary>Compute the name of an object, without inserting it.</summary>
	/// <param name="type">type code of the object to store.</param>
	/// <param name="data">complete content of the object.</param>
	/// <param name="off">first position within <c>data</c>.</param>
	/// <param name="len">number of bytes to copy from <c>data</c>.</param>
	/// <returns>the name of the object.</returns>
	public virtual ObjectId IdFor(int type, byte[] data, int off, int len) {
		SHA1 md = SHA1.NewInstance();
		md.Update(Constants.EncodedTypeString(type));
		md.Update(unchecked((byte)(' ')));
		md.Update(Constants.EncodeASCII(len));
		md.Update(unchecked((byte)(0)));
		md.Update(data, off, len);
		return md.ToObjectId();
	}

	/// <summary>Compute the name of an object, without inserting it.</summary>
	/// <param name="objectType">type code of the object to store.</param>
	/// <param name="length">number of bytes to scan from <c>in</c>.</param>
	/// <param name="in">
	/// stream providing the object content. The caller is responsible
	///            for closing the stream.
	/// </param>
	/// <returns>the name of the object.</returns>
	/// <exception cref="System.IO.IOException">the source stream could not be read.</exception>
	public virtual ObjectId IdFor(int objectType, long length, InputStream @in) {
		SHA1 md = SHA1.NewInstance();
		md.Update(Constants.EncodedTypeString(objectType));
		md.Update(unchecked((byte)(' ')));
		md.Update(Constants.EncodeASCII(length));
		md.Update(unchecked((byte)(0)));
		byte[] buf = Buffer();
		while (length > 0) {
			int n = @in.Read(buf, 0, (int)JavaMath.Min(length, buf.Length));
			if (n < 0) {
				throw new System.IO.EndOfStreamException(JGitText.Get().unexpectedEndOfInput);
			}
			md.Update(buf, 0, n);
			length -= n;
		}
		return md.ToObjectId();
	}

	/// <summary>Compute the ObjectId for the given tree without inserting it.</summary>
	/// <param name="formatter">a <see cref="TreeFormatter"/> object.</param>
	/// <returns>the computed ObjectId</returns>
	public virtual ObjectId IdFor(TreeFormatter formatter) {
		return formatter.ComputeId(this);
	}

	/// <summary>Insert a single tree into the store, returning its unique name.</summary>
	/// <param name="formatter">the formatter containing the proposed tree's data.</param>
	/// <returns>the name of the tree object.</returns>
	/// <exception cref="System.IO.IOException">the object could not be stored.</exception>
	public ObjectId Insert(TreeFormatter formatter) {
		// Delegate to the formatter, as then it can pass the raw internal
		// buffer back to this inserter, avoiding unnecessary data copying.
		//
		return formatter.InsertTo(this);
	}

	/// <summary>Insert a single commit into the store, returning its unique name.</summary>
	/// <param name="builder">the builder containing the proposed commit's data.</param>
	/// <returns>the name of the commit object.</returns>
	/// <exception cref="System.IO.IOException">the object could not be stored.</exception>
	public ObjectId Insert(CommitBuilder builder) {
		return Insert(Constants.OBJ_COMMIT, builder.Build());
	}

	/// <summary>Insert a single annotated tag into the store, returning its unique name.</summary>
	/// <param name="builder">the builder containing the proposed tag's data.</param>
	/// <returns>the name of the tag object.</returns>
	/// <exception cref="System.IO.IOException">the object could not be stored.</exception>
	public ObjectId Insert(TagBuilder builder) {
		return Insert(Constants.OBJ_TAG, builder.Build());
	}

	/// <summary>Insert a single object into the store, returning its unique name.</summary>
	/// <param name="type">type code of the object to store.</param>
	/// <param name="data">complete content of the object.</param>
	/// <returns>the name of the object.</returns>
	/// <exception cref="System.IO.IOException">the object could not be stored.</exception>
	public virtual ObjectId Insert(int type, byte[] data) {
		return Insert(type, data, 0, data.Length);
	}

	/// <summary>Insert a single object into the store, returning its unique name.</summary>
	/// <param name="type">type code of the object to store.</param>
	/// <param name="data">complete content of the object.</param>
	/// <param name="off">first position within <c>data</c>.</param>
	/// <param name="len">number of bytes to copy from <c>data</c>.</param>
	/// <returns>the name of the object.</returns>
	/// <exception cref="System.IO.IOException">the object could not be stored.</exception>
	public virtual ObjectId Insert(int type, byte[] data, int off, int len) {
		return Insert(type, len, new ByteArrayInputStream(data, off, len));
	}

	/// <summary>Insert a single object into the store, returning its unique name.</summary>
	/// <param name="objectType">type code of the object to store.</param>
	/// <param name="length">number of bytes to copy from <c>in</c>.</param>
	/// <param name="in">
	/// stream providing the object content. The caller is responsible
	///            for closing the stream.
	/// </param>
	/// <returns>the name of the object.</returns>
	/// <exception cref="System.IO.IOException">
	/// the object could not be stored, or the source stream could
	///             not be read.
	/// </exception>
	public abstract ObjectId Insert(int objectType, long length, InputStream @in);

	/// <summary>Initialize a parser to read from a pack formatted stream.</summary>
	/// <param name="in">
	/// the input stream. The stream is not closed by the parser, and
	///            must instead be closed by the caller once parsing is complete.
	/// </param>
	/// <returns>the pack parser.</returns>
	/// <exception cref="System.IO.IOException">
	/// the parser instance, which can be configured and then used to
	///             parse objects into the ObjectDatabase.
	/// </exception>
	public abstract PackParser NewPackParser(InputStream @in);

	/// <summary>Open a reader for objects that may have been written by this inserter.</summary>
	/// <returns>
	/// reader for any object, including an object recently inserted by
	///         this inserter since the last flush.
	/// </returns>
	/// <remarks>
	/// <para>
	/// The returned reader allows the calling thread to read back recently
	/// inserted objects without first calling <c>flush()</c> to make them
	/// visible to the repository. The returned reader should only be used from
	/// the same thread as the inserter. Objects written by this inserter may not
	/// be visible to <c>this.newReader().newReader()</c>.
	/// </para><para>
	/// The returned reader should return this inserter instance from <see cref="ObjectReader.CreatedFromInserter"/>.
	/// </para><para>
	/// Behavior is undefined if an insert method is called on the inserter in the
	/// middle of reading from an <see cref="ObjectStream"/> opened from this reader. For
	/// example, reading the remainder of the object may fail, or newly written
	/// data may even be corrupted. Interleaving whole object reads (including
	/// streaming reads) with inserts is fine, just not interleaving streaming
	/// partial object reads with inserts.</para>
	/// </remarks>
	public abstract ObjectReader NewReader();

	/// <summary>Make all inserted objects visible.</summary>
	/// <exception cref="System.IO.IOException">
	/// the flush could not be completed; objects inserted thus far
	///             are in an indeterminate state.
	/// </exception>
	/// <remarks>
	/// The flush may take some period of time to make the objects available to
	/// other threads.
	/// </remarks>
	public abstract void Flush();

	/// <summary>Release any resources used by this inserter.</summary>
	/// <remarks>
	/// An inserter that has been released can be used again, but may need to be
	/// released after the subsequent usage.
	/// </remarks>
	public abstract void Close();
}
