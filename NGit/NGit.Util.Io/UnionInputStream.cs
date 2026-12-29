/*
 * Copyright (C) 2009, 2013 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;

/*
 * An InputStream which reads from one or more InputStreams.
 * <p>
 * This stream may enter into an EOF state, returning -1 from any of the read
 * methods, and then later successfully read additional bytes if a new
 * InputStream is added after reaching EOF.
 * <p>
 * Currently this stream does not support the mark/reset APIs. If mark and later
 * reset functionality is needed the caller should wrap this stream with a
 * {@link java.io.BufferedInputStream}.
 */
public class UnionInputStream : InputStream {
	internal sealed class InputStream_1 : InputStream {
		internal InputStream_1() {
		}

		public override int Read() {
			return -1;
		}
	}

	private static readonly InputStream EOF = new InputStream_1();

	private readonly Deque<InputStream> streams = new ArrayDeque<InputStream>();

	/*
	 * Create an empty InputStream that is currently at EOF state.
	 */
	public UnionInputStream() {
		// Do nothing.
	}

	/*
	 * Create an InputStream that is a union of the individual streams.
	 * <p>
	 * As each stream reaches EOF, it will be automatically closed before bytes
	 * from the next stream are read.
	 *
	 * @param inputStreams
	 *            streams to be pushed onto this stream.
	 */
	public UnionInputStream(params InputStream[] inputStreams) {
		foreach (InputStream i in inputStreams) {
			Add(i);
		}
	}

	private InputStream Head() {
		return streams.IsEmpty() ? EOF : streams.GetFirst();
	}

	private void Pop() {
		if (!streams.IsEmpty()) {
			streams.RemoveFirst().Close();
		}
	}

	/*
	 * Add the given InputStream onto the end of the stream queue.
	 * <p>
	 * When the stream reaches EOF it will be automatically closed.
	 *
	 * @param in
	 *            the stream to add; must not be null.
	 */
	public virtual void Add(InputStream @in) {
		streams.Add(@in);
	}

	/*
	 * Returns true if there are no more InputStreams in the stream queue.
	 * <p>
	 * If this method returns {@code true} then all read methods will signal EOF
	 * by returning -1, until another InputStream has been pushed into the queue
	 * with {@link #add(InputStream)}.
	 *
	 * @return true if there are no more streams to read from.
	 */
	public virtual bool IsEmpty() {
		return streams.IsEmpty();
	}

	public override int Read() {
		for (; ; ) {
			InputStream @in = Head();
			int r = @in.Read();
			if (0 <= r) {
				return r;
			}
			else if (@in == EOF) {
				return -1;
			}
			else {
				Pop();
			}
		}
	}

	public override int Read(byte[] b, int off, int len) {
		if (len == 0) {
			return 0;
		}
		for (; ; ) {
			InputStream @in = Head();
			int n = @in.Read(b, off, len);
			if (0 < n) {
				return n;
			}
			else if (@in == EOF) {
				return -1;
			}
			else {
				Pop();
			}
		}
	}

	public override int Available() {
		return Head().Available();
	}

	public override long Skip(long count) {
		long skipped = 0;
		long cnt = count;
		while (0 < cnt) {
			InputStream @in = Head();
			long n = @in.Skip(cnt);
			if (0 < n) {
				skipped += n;
				cnt -= n;
			}
			else if (@in == EOF) {
				return skipped;
			}
			else {
				// Is this stream at EOF? We can't tell from skip alone.
				// Read one byte to test for EOF, discard it if we aren't
				// yet at EOF.
				//
				int r = @in.Read();
				if (r < 0) {
					Pop();
					if (0 < skipped) {
						break;
					}
				}
				else {
					skipped += 1;
					cnt -= 1;
				}
			}
		}
		return skipped;
	}

	public override void Close() {
		System.IO.IOException err = null;
		foreach (InputStream stream in streams) {
			try {
				stream.Close();
			}
			catch (System.IO.IOException closeError) {
				err = closeError;
			}
		}
		streams.Clear();
		if (err != null) {
			throw err;
		}
	}
}
