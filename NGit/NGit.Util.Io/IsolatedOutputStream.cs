/*
 * Copyright (C) 2016, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>OutputStream isolated from interrupts.</summary>
/// <remarks>
/// <para>
/// Wraps an OutputStream to prevent interrupts during writes from being made
/// visible to that stream instance. This works around buggy or difficult
/// OutputStream implementations that cannot gracefully handle an interrupt
/// during write.
/// </para><para>
/// Every write (or flush) requires a context switch to another thread. Callers
/// should wrap this stream with <c>BufferedOutputStream</c> using a suitable
/// buffer size to amortize the cost of context switches.</para>
/// </remarks>
public class IsolatedOutputStream : OutputStream {
	private readonly OutputStream dst;

	private readonly ExecutorService copier;

	private Future<object> pending;

	/// <summary>Wraps an OutputStream.</summary>
	/// <param name="out">stream to send all writes to.</param>
	public IsolatedOutputStream(OutputStream @out) {
		dst = @out;
		copier = new ThreadPoolExecutor(1, 1, 0, TimeUnit.MILLISECONDS, new ArrayBlockingQueue<Runnable>(1), new IsolatedOutputStream.NamedThreadFactory());
	}

	public override void Write(int ch) {
		Write(new byte[] { (byte)ch }, 0, 1);
	}

	public override void Write(byte[] buf, int pos, int cnt) {
		CheckClosed();
		Execute(new CallableLambda<object>(() => {
			dst.Write(buf, pos, cnt);
			return null;
		}));
	}

	public override void Flush() {
		CheckClosed();
		Execute(new CallableLambda<object>(() => {
			dst.Flush();
			return null;
		}));
	}

	public override void Close() {
		if (!copier.IsShutdown()) {
			try {
				if (pending == null || TryCleanClose()) {
					CleanClose();
				}
				else {
					DirtyClose();
				}
			}
			finally {
				copier.Shutdown();
			}
		}
	}

	private bool TryCleanClose() {
		/*
		 * If the caller stopped waiting for a prior write or flush, they could
		 * be trying to close a stream that is still in-use. Check if the prior
		 * operation ended in a predictable way.
		 */
		try {
			pending.Get(0, TimeUnit.MILLISECONDS);
			pending = null;
			return true;
		}
		catch (TimeoutException e) {
			return false;
		}
		catch (System.Threading.ThreadInterruptedException e) {
			return false;
		}
		catch (ExecutionException e) {
			pending = null;
			return true;
		}
	}

	private void CleanClose() {
		Execute(new CallableLambda<object>(() => {
			dst.Close();
			return null;
		}));
	}

	private void DirtyClose() {
		/*
		 * Interrupt any still pending write or flush operation. This may cause
		 * massive failures inside of the stream, but its going to be closed as
		 * the next step.
		 */
		pending.Cancel(true);
		Future<object> close;
		try {
			close = copier.Submit<object>(new CallableLambda<object>(() => {
				dst.Close();
				return null;
			}));
		}
		catch (RejectedExecutionException e) {
			throw new System.IO.IOException(Throwables.TextOf(e), e);
		}
		try {
			close.Get(200, TimeUnit.MILLISECONDS);
		}
		catch (System.Threading.ThreadInterruptedException e) {
			close.Cancel(true);
			throw new System.IO.IOException(Throwables.TextOf(e), e);
		}
		catch (TimeoutException e) {
			close.Cancel(true);
			throw new System.IO.IOException(Throwables.TextOf(e), e);
		}
		catch (ExecutionException e) {
			throw new System.IO.IOException(Throwables.TextOf(e.GetCause()), e.GetCause());
		}
	}

	private void CheckClosed() {
		if (copier.IsShutdown()) {
			throw new System.IO.IOException(JGitText.Get().closed);
		}
	}

	private void Execute(Callable<object> task) {
		if (pending != null) {
			// Check (and rethrow) any prior failed operation.
			CheckedGet(pending);
		}
		try {
			pending = copier.Submit<object>(task);
		}
		catch (RejectedExecutionException e) {
			throw new System.IO.IOException(Throwables.TextOf(e), e);
		}
		CheckedGet(pending);
		pending = null;
	}

	private static void CheckedGet(Future<object> future) {
		try {
			future.Get();
		}
		catch (System.Threading.ThreadInterruptedException e) {
			throw Interrupted(e);
		}
		catch (ExecutionException e) {
			throw new System.IO.IOException(Throwables.TextOf(e.GetCause()), e.GetCause());
		}
	}

	private static InterruptedIOException Interrupted(System.Threading.ThreadInterruptedException c) {
		InterruptedIOException e = new InterruptedIOException();
		e.InitCause(c);
		return e;
	}

	internal class NamedThreadFactory : ThreadFactory {
		internal static readonly AtomicInteger cnt = new AtomicInteger();

		public virtual Thread NewThread(Runnable r) {
			int n = cnt.IncrementAndGet();
			string name = (typeof(IsolatedOutputStream)).GetSimpleName() + '-' + n;
			return new Thread(r, name);
		}
	}
}
