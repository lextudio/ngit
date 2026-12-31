/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using IProgressMonitor = NGit.IProgressMonitor;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;

/// <summary>A fully buffered output stream.</summary>
/// <remarks>
/// Subclasses determine the behavior when the in-memory buffer capacity has been
/// exceeded and additional bytes are still being received for output.
/// </remarks>
public abstract class TemporaryBuffer : OutputStream {
	/// <summary>Default limit for in-core storage.</summary>
	[Sharpen.JavaName("DEFAULT_IN_CORE_LIMIT")] protected internal const int DefaultInCoreLimit = 1024 * 1024;

	/// <summary>Chain of data, if we are still completely in-core; otherwise null.</summary>
	internal ArrayList<TemporaryBuffer.Block> blocks;

	/// <summary>Maximum number of bytes we will permit storing in memory.</summary>
	/// <remarks>
	/// When this limit is reached the data will be shifted to a file on disk,
	/// preventing the JVM heap from growing out of control.
	/// </remarks>
	private int inCoreLimit;

	/// <summary>Initial size of block list.</summary>
	private int initialBlocks;

	/// <summary>If <c>inCoreLimit</c> has been reached, remainder goes here.</summary>
	private OutputStream overflow;

	private bool destroyed;

	/// <summary>Create a new empty temporary buffer.</summary>
	/// <param name="limit">
	/// maximum number of bytes to store in memory before entering the
	///            overflow output path; also used as the estimated size.
	/// </param>
	protected internal TemporaryBuffer(int limit) : this(limit, limit) {
	}

	/// <summary>Create a new empty temporary buffer.</summary>
	/// <param name="estimatedSize">
	/// estimated size of storage used, to size the initial list of
	///            block pointers.
	/// </param>
	/// <param name="limit">
	/// maximum number of bytes to store in memory before entering the
	///            overflow output path.
	/// </param>
	protected internal TemporaryBuffer(int estimatedSize, int limit) {
		if (estimatedSize > limit) {
			throw new System.ArgumentException();
		}
		this.inCoreLimit = limit;
		this.initialBlocks = (estimatedSize - 1) / TemporaryBuffer.Block.Sz + 1;
		Reset();
	}

	/// <inheritdoc/>
	public override void Write(int b) {
		CheckDestroyed();
		if (overflow != null) {
			overflow.Write(b);
			return;
		}
		TemporaryBuffer.Block s = Last();
		if (s.IsFull) {
			if (ReachedInCoreLimit()) {
				overflow.Write(b);
				return;
			}
			s = new TemporaryBuffer.Block();
			blocks.Add(s);
		}
		s.buffer[s.count++] = (byte)b;
	}

	/// <inheritdoc/>
	public override void Write(byte[] b, int off, int len) {
		CheckDestroyed();
		if (overflow == null) {
			while (len > 0) {
				TemporaryBuffer.Block s = Last();
				if (s.IsFull) {
					if (ReachedInCoreLimit()) {
						break;
					}
					s = new TemporaryBuffer.Block();
					blocks.Add(s);
				}
				int n = JavaMath.Min(s.buffer.Length - s.count, len);
				JavaSystem.Arraycopy(b, off, s.buffer, s.count, n);
				s.count += n;
				len -= n;
				off += n;
			}
		}
		if (len > 0) {
			overflow.Write(b, off, len);
		}
	}

	/// <summary>Dumps the entire buffer into the overflow stream, and flushes it.</summary>
	/// <exception cref="System.IO.IOException">
	/// the overflow stream cannot be started, or the buffer contents
	///             cannot be written to it, or it failed to flush.
	/// </exception>
	protected internal virtual void DoFlush() {
		if (overflow == null) {
			SwitchToOverflow();
		}
		overflow.Flush();
	}

	/// <summary>Copy all bytes remaining on the input stream into this buffer.</summary>
	/// <param name="in">the stream to read from, until EOF is reached.</param>
	/// <exception cref="System.IO.IOException">
	/// an error occurred reading from the input stream, or while
	///             writing to a local temporary file.
	/// </exception>
	public virtual void Copy(InputStream @in) {
		CheckDestroyed();
		if (blocks != null) {
			for (; ; ) {
				TemporaryBuffer.Block s = Last();
				if (s.IsFull) {
					if (ReachedInCoreLimit()) {
						break;
					}
					s = new TemporaryBuffer.Block();
					blocks.Add(s);
				}
				int n = @in.Read(s.buffer, s.count, s.buffer.Length - s.count);
				if (n < 1) {
					return;
				}
				s.count += n;
			}
		}
		byte[] tmp = new byte[TemporaryBuffer.Block.Sz];
		int n_1;
		while ((n_1 = @in.Read(tmp)) > 0) {
			overflow.Write(tmp, 0, n_1);
		}
	}

	/// <summary>Obtain the length (in bytes) of the buffer.</summary>
	/// <returns>total length of the buffer, in bytes.</returns>
	/// <remarks>The length is only accurate after <c>close()</c> has been invoked.</remarks>
	public virtual long Length() {
		CheckDestroyedUnchecked();
		return InCoreLength();
	}

	private long InCoreLength() {
		TemporaryBuffer.Block last = Last();
		return ((long)blocks.Size() - 1) * TemporaryBuffer.Block.Sz + last.count;
	}

	/// <summary>Convert this buffer's contents into a contiguous byte array.</summary>
	/// <returns>the complete byte array; length matches <see cref="TemporaryBuffer.Length"/>.</returns>
	/// <exception cref="System.IO.IOException">an error occurred reading from a local temporary file</exception>
	/// <remarks>The buffer is only complete after <c>close()</c> has been invoked.</remarks>
	public virtual byte[] ToByteArray() {
		CheckDestroyed();
		long len = Length();
		if (Integer.MAX_VALUE < len) {
			throw new System.OutOfMemoryException(JGitText.Get().lengthExceedsMaximumArraySize);
		}
		byte[] @out = new byte[(int)len];
		int outPtr = 0;
		foreach (TemporaryBuffer.Block b in blocks) {
			JavaSystem.Arraycopy(b.buffer, 0, @out, outPtr, b.count);
			outPtr += b.count;
		}
		return @out;
	}

	/// <summary>
	/// Convert first <c>limit</c> number of bytes of the buffer content to
	/// String.
	/// </summary>
	/// <param name="limit">the maximum number of bytes to be converted to String</param>
	/// <returns>
	/// first <c>limit</c> number of bytes of the buffer content
	///         converted to String.
	/// </returns>
	public virtual string ToString(int limit) {
		try {
			return RawParseUtils.Decode(ToByteArray(limit));
		}
		catch (System.IO.IOException e) {
			throw new UncheckedIOException(e);
		}
	}

	/// <summary>
	/// Convert this buffer's contents into a contiguous byte array. If this size
	/// of the buffer exceeds the limit only return the first <c>limit</c> bytes
	/// </summary>
	/// <param name="limit">the maximum number of bytes to be returned</param>
	/// <returns>the byte array limited to <c>limit</c> bytes.</returns>
	/// <exception cref="System.IO.IOException">an error occurred reading from a local temporary file</exception>
	/// <remarks>The buffer is only complete after <c>close()</c> has been invoked.</remarks>
	public virtual byte[] ToByteArray(int limit) {
		CheckDestroyed();
		long len = JavaMath.Min(Length(), limit);
		if (Integer.MAX_VALUE < len) {
			throw new System.OutOfMemoryException(JGitText.Get().lengthExceedsMaximumArraySize);
		}
		int length = (int)len;
		byte[] @out = new byte[length];
		int outPtr = 0;
		foreach (TemporaryBuffer.Block b in blocks) {
			int toCopy = JavaMath.Min(length - outPtr, b.count);
			JavaSystem.Arraycopy(b.buffer, 0, @out, outPtr, toCopy);
			outPtr += toCopy;
			if (outPtr == length) {
				break;
			}
		}
		return @out;
	}

	/// <summary>Send this buffer to an output stream.</summary>
	/// <param name="os">stream to send this buffer's complete content to.</param>
	/// <param name="pm">
	/// if not null progress updates are sent here. Caller should
	///            initialize the task and the number of work units to <c>
	///            length()/1024</c>.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// an error occurred reading from a temporary file on the local
	///             system, or writing to the output stream.
	/// </exception>
	/// <remarks>
	/// This method may only be invoked after <c>close()</c> has completed
	/// normally, to ensure all data is completely transferred.
	/// </remarks>
	public virtual void WriteTo(OutputStream os, IProgressMonitor pm) {
		CheckDestroyed();
		if (pm == null) {
			pm = NullProgressMonitor.Instance;
		}
		foreach (TemporaryBuffer.Block b in blocks) {
			os.Write(b.buffer, 0, b.count);
			pm.Update(b.count / 1024);
		}
	}

	/// <summary>Open an input stream to read from the buffered data.</summary>
	/// <returns>
	/// a stream to read from the buffer. The caller must close the
	///         stream when it is no longer useful.
	/// </returns>
	/// <exception cref="System.IO.IOException">an error occurred opening the temporary file.</exception>
	/// <remarks>
	/// This method may only be invoked after <c>close()</c> has completed
	/// normally, to ensure all data is completely transferred.
	/// </remarks>
	public virtual InputStream OpenInputStream() {
		CheckDestroyed();
		return new TemporaryBuffer.BlockInputStream(this);
	}

	internal sealed class BlockInputStream_1 : TemporaryBuffer.BlockInputStream {
		internal BlockInputStream_1(TemporaryBuffer outer_, TemporaryBuffer base_) : base(base_) {
			this.outer_ = outer_;
		}

		public override void Close() {
			base.Close();
			outer_.Destroy();
		}

		internal readonly TemporaryBuffer outer_;
	}

	/// <summary>
	/// Same as <see cref="TemporaryBuffer.OpenInputStream"/> but handling destruction of any
	/// associated resources automatically when closing the returned stream.
	/// </summary>
	/// <returns>
	/// an InputStream which will automatically destroy any associated
	///         temporary file on <c>close()</c>
	/// </returns>
	/// <exception cref="System.IO.IOException">in case of an error.</exception>
	public virtual InputStream OpenInputStreamWithAutoDestroy() {
		CheckDestroyed();
		return new BlockInputStream_1(this, this);
	}

	/// <summary>Reset this buffer for reuse, purging all buffered content.</summary>
	public virtual void Reset() {
		if (destroyed) {
			return;
		}
		CloseOverflow();
		if (blocks != null) {
			blocks.Clear();
		}
		else {
			blocks = new ArrayList<TemporaryBuffer.Block>(initialBlocks);
		}
		blocks.Add(new TemporaryBuffer.Block(JavaMath.Min(inCoreLimit, TemporaryBuffer.Block.Sz)));
	}

	/// <summary>Open the overflow output stream, so the remaining output can be stored.</summary>
	/// <returns>
	/// the output stream to receive the buffered content, followed by
	///         the remaining output.
	/// </returns>
	/// <exception cref="System.IO.IOException">the buffer cannot create the overflow stream.</exception>
	protected internal abstract OutputStream Overflow();

	private TemporaryBuffer.Block Last() {
		return blocks.Get(blocks.Size() - 1);
	}

	private bool ReachedInCoreLimit() {
		if (InCoreLength() < inCoreLimit) {
			return false;
		}
		SwitchToOverflow();
		return true;
	}

	private void SwitchToOverflow() {
		overflow = Overflow();
		TemporaryBuffer.Block last = blocks.Remove(blocks.Size() - 1);
		foreach (TemporaryBuffer.Block b in blocks) {
			overflow.Write(b.buffer, 0, b.count);
		}
		blocks = null;
		overflow = new BufferedOutputStream(overflow, TemporaryBuffer.Block.Sz);
		overflow.Write(last.buffer, 0, last.count);
	}

	public override void Close() {
		if (destroyed) {
			return;
		}
		CloseOverflow();
	}

	/// <summary>Clear this buffer so it has no data, and cannot be used again.</summary>
	public virtual void Destroy() {
		destroyed = true;
		blocks = null;
		CloseOverflow();
	}

	private void CloseOverflow() {
		if (overflow != null) {
			try {
				overflow.Close();
			}
			catch (System.IO.IOException err) {
				// We shouldn't encounter an error closing the file.
			}
			finally {
				overflow = null;
			}
		}
	}

	private void CheckDestroyed() {
		if (destroyed) {
			throw new System.IO.IOException(JGitText.Get().temporaryBufferIsDestroyed);
		}
	}

	private void CheckDestroyedUnchecked() {
		if (destroyed) {
			throw new UncheckedIOException(new System.IO.IOException(JGitText.Get().temporaryBufferIsDestroyed));
		}
	}

	/// <summary>A fully buffered output stream using local disk storage for large data.</summary>
	/// <remarks>
	/// <para>
	/// Initially this output stream buffers to memory and is therefore similar
	/// to ByteArrayOutputStream, but it shifts to using an on disk temporary
	/// file if the output gets too large.
	/// </para><para>
	/// The content of this buffered stream may be sent to another OutputStream
	/// only after this stream has been properly closed by <c>close()</c>.</para>
	/// </remarks>
	public class LocalFile : TemporaryBuffer {
		/// <summary>Directory to store the temporary file under.</summary>
		internal readonly File directory;

		/// <summary>Location of our temporary file if we are on disk; otherwise null.</summary>
		/// <remarks>
		/// If we exceeded the <c>inCoreLimit</c> we nulled out <c>blocks</c>
		/// and created this file instead. All output goes here through
		/// <c>overflow</c>.
		/// </remarks>
		internal File onDiskFile;

		/// <summary>Create a new temporary buffer, limiting memory usage.</summary>
		/// <param name="directory">
		/// if the buffer has to spill over into a temporary file, the
		///            directory where the file should be saved. If null the
		///            system default temporary directory (for example /tmp) will
		///            be used instead.
		/// </param>
		public LocalFile(File directory) : this(directory, DefaultInCoreLimit) {
		}

		/// <summary>Create a new temporary buffer, limiting memory usage.</summary>
		/// <param name="directory">
		/// if the buffer has to spill over into a temporary file, the
		///            directory where the file should be saved. If null the
		///            system default temporary directory (for example /tmp) will
		///            be used instead.
		/// </param>
		/// <param name="inCoreLimit">
		/// maximum number of bytes to store in memory. Storage beyond
		///            this limit will use the local file.
		/// </param>
		public LocalFile(File directory, int inCoreLimit) : base(inCoreLimit) {
			this.directory = directory;
		}

		protected internal override OutputStream Overflow() {
			onDiskFile = File.CreateTempFile("jgit_", ".buf", directory);
			//$NON-NLS-1$ //$NON-NLS-2$
			return new BufferedOutputStream(new FileOutputStream(onDiskFile));
		}

		public override long Length() {
			base.CheckDestroyedUnchecked();
			if (onDiskFile == null) {
				return base.Length();
			}
			return onDiskFile.Length();
		}

		public override byte[] ToByteArray() {
			if (onDiskFile == null) {
				return base.ToByteArray();
			}
			long len = Length();
			if (Integer.MAX_VALUE < len) {
				throw new System.OutOfMemoryException(JGitText.Get().lengthExceedsMaximumArraySize);
			}
			byte[] @out = new byte[(int)len];
			using (FileInputStream @in = new FileInputStream(onDiskFile))
			{
				IO.ReadFully(@in, @out, 0, (int)len);
			}
			return @out;
		}

		public override byte[] ToByteArray(int limit) {
			if (onDiskFile == null) {
				return base.ToByteArray(limit);
			}
			long len = JavaMath.Min(Length(), limit);
			if (Integer.MAX_VALUE < len) {
				throw new System.OutOfMemoryException(JGitText.Get().lengthExceedsMaximumArraySize);
			}
			byte[] @out = new byte[(int)len];
			using (FileInputStream @in = new FileInputStream(onDiskFile))
			{
				int read = 0;
				int chunk;
				while ((chunk = @in.Read(@out, read, @out.Length - read)) >= 0) {
					read += chunk;
					if (read == @out.Length) {
						break;
					}
				}
			}
			return @out;
		}

		public override void WriteTo(OutputStream os, IProgressMonitor pm) {
			if (onDiskFile == null) {
				base.WriteTo(os, pm);
				return;
			}
			if (pm == null) {
				pm = NullProgressMonitor.Instance;
			}
			using (FileInputStream @in = new FileInputStream(onDiskFile))
			{
				int cnt;
				byte[] buf = new byte[TemporaryBuffer.Block.Sz];
				while ((cnt = @in.Read(buf)) >= 0) {
					os.Write(buf, 0, cnt);
					pm.Update(cnt / 1024);
				}
			}
		}

		public override InputStream OpenInputStream() {
			if (onDiskFile == null) {
				return base.OpenInputStream();
			}
			return Files.NewInputStream(onDiskFile.ToPath());
		}

		internal sealed class FilterInputStream_2 : FilterInputStream {
			internal FilterInputStream_2(TemporaryBuffer.LocalFile outer_, InputStream base0_) : base(base0_) {
				this.outer_ = outer_;
			}

			public override void Close() {
				base.Close();
				outer_.Destroy();
			}

			internal readonly TemporaryBuffer.LocalFile outer_;
		}

		public override InputStream OpenInputStreamWithAutoDestroy() {
			if (onDiskFile == null) {
				return base.OpenInputStreamWithAutoDestroy();
			}
			return new FilterInputStream_2(this, Files.NewInputStream(onDiskFile.ToPath()));
		}

		public override void Destroy() {
			base.Destroy();
			if (onDiskFile != null) {
				try {
					if (!onDiskFile.Delete()) {
						onDiskFile.DeleteOnExit();
					}
				}
				finally {
					onDiskFile = null;
				}
			}
		}
	}

	/// <summary>A temporary buffer that will never exceed its in-memory limit.</summary>
	/// <remarks>
	/// If the in-memory limit is reached an IOException is thrown, rather than
	/// attempting to spool to local disk.
	/// </remarks>
	public class Heap : TemporaryBuffer {
		/// <summary>Create a new heap buffer with a maximum storage limit.</summary>
		/// <param name="limit">
		/// maximum number of bytes that can be stored in this buffer;
		///            also used as the estimated size. Storing beyond this many
		///            will cause an IOException to be thrown during write.
		/// </param>
		public Heap(int limit) : base(limit) {
		}

		/// <summary>Create a new heap buffer with a maximum storage limit.</summary>
		/// <param name="estimatedSize">
		/// estimated size of storage used, to size the initial list of
		///            block pointers.
		/// </param>
		/// <param name="limit">
		/// maximum number of bytes that can be stored in this buffer.
		///            Storing beyond this many will cause an IOException to be
		///            thrown during write.
		/// </param>
		public Heap(int estimatedSize, int limit) : base(estimatedSize, limit) {
		}

		protected internal override OutputStream Overflow() {
			throw new System.IO.IOException(JGitText.Get().inMemoryBufferLimitExceeded);
		}
	}

	internal class Block {
		[Sharpen.JavaName("SZ")] internal const int Sz = 8 * 1024;

		internal readonly byte[] buffer;

		internal int count;

		internal Block() {
			buffer = new byte[Sz];
		}

		internal Block(int sz) {
			buffer = new byte[sz];
		}

		internal virtual bool IsFull => count == buffer.Length;
	}

	internal class BlockInputStream : InputStream {
		internal byte[] singleByteBuffer;

		internal int blockIndex;

		internal TemporaryBuffer.Block block;

		internal int blockPos;

		internal BlockInputStream(TemporaryBuffer outer_) {
			this.outer_ = outer_;
			block = outer_.blocks.Get(blockIndex);
		}

		public override int Read() {
			if (singleByteBuffer == null) {
				singleByteBuffer = new byte[1];
			}
			int n = Read(singleByteBuffer);
			return n == 1 ? singleByteBuffer[0] & 0xff : -1;
		}

		public override long Skip(long cnt) {
			long skipped = 0;
			while (0 < cnt) {
				int n = (int)JavaMath.Min(block.count - blockPos, cnt);
				if (0 < n) {
					blockPos += n;
					skipped += n;
					cnt -= n;
				}
				else if (NextBlock()) {
					continue;
				}
				else {
					break;
				}
			}
			return skipped;
		}

		public override int Read(byte[] b, int off, int len) {
			if (len == 0) {
				return 0;
			}
			int copied = 0;
			while (0 < len) {
				int c = JavaMath.Min(block.count - blockPos, len);
				if (0 < c) {
					JavaSystem.Arraycopy(block.buffer, blockPos, b, off, c);
					blockPos += c;
					off += c;
					len -= c;
					copied += c;
				}
				else if (NextBlock()) {
					continue;
				}
				else {
					break;
				}
			}
			return 0 < copied ? copied : -1;
		}

		internal bool NextBlock() {
			if (++blockIndex < outer_.blocks.Size()) {
				block = outer_.blocks.Get(blockIndex);
				blockPos = 0;
				return true;
			}
			return false;
		}

		internal readonly TemporaryBuffer outer_;
	}
}
