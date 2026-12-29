/*
 * Copyright (C) 2026, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Util;

using Sharpen;
using CheckoutLimits = NGit.Dircache.CheckoutLimits;
using JGitText = NGit.Internal.JGitText;

/* Tracks cumulative byte and file-count write budgets for a single checkout. */
public class CheckoutLimiter {
	/*
	 * Thrown when a checkout operation exceeds configured per-operation write
	 * limits.
	 */
	public class CheckoutLimitExceededException : System.IO.IOException {
		/* Which configured checkout write limit was exceeded. */
		public class Reason : Sharpen.Enum {
			/* Per-operation checkout byte write limit exceeded. */
			public static readonly Reason BYTES_EXCEEDED = (Reason)new Reason().Init("BYTES_EXCEEDED", 0);

			/* Per-operation checkout file write count limit exceeded. */
			public static readonly Reason FILE_COUNT_EXCEEDED = (Reason)new Reason().Init("FILE_COUNT_EXCEEDED", 1);

			private static readonly Reason[] values_ = { BYTES_EXCEEDED, FILE_COUNT_EXCEEDED };

			public static Reason[] Values() {
				return (Reason[])values_.Clone();
			}

			public static Reason ValueOf(string name) {
				return (Reason)Sharpen.Enum.ValueOf(typeof(Reason), name);
			}
		}

		internal readonly CheckoutLimiter.CheckoutLimitExceededException.Reason reason;

		internal readonly long limit;

		internal CheckoutLimitExceededException(CheckoutLimiter.CheckoutLimitExceededException.Reason reason, long limit) : base(FormatMessage(Objects.RequireNonNull<CheckoutLimiter.CheckoutLimitExceededException.Reason>(reason), limit)) {
			this.reason = reason;
			this.limit = limit;
		}

		/*
		 * Returns which configured checkout write limit was exceeded.
		 *
		 * @return the exceeded limit reason
		 */
		public virtual CheckoutLimiter.CheckoutLimitExceededException.Reason GetReason() {
			return reason;
		}

		/*
		 * Returns the configured limit value that was exceeded.
		 *
		 * @return the configured byte or file-count limit
		 */
		public virtual long GetLimit() {
			return limit;
		}

		internal static string FormatMessage(CheckoutLimiter.CheckoutLimitExceededException.Reason reason, long limit) {
			switch (reason.Ordinal()) {
			case 0 /* BYTES_EXCEEDED */:
				return MessageFormat.Format(JGitText.Get().checkoutExceededMaxBytes, Long.ValueOf(limit));
			case 1 /* FILE_COUNT_EXCEEDED */:
				return MessageFormat.Format(JGitText.Get().checkoutExceededMaxFiles, Long.ValueOf(limit));
			default:
				throw new System.InvalidOperationException();
			}
		}
	}

	private static readonly CheckoutLimiter NOOP = new CheckoutLimiter.NoopCheckoutLimiter();

	private readonly long maxBytes;

	private readonly int maxFiles;

	private long usedBytes;

	private int fileCount;

	internal CheckoutLimiter(CheckoutLimits limits) {
		this.maxBytes = limits.MaxBytes();
		this.maxFiles = limits.MaxFiles();
	}

	/*
	 * Creates a fresh limiter for the given checkout limits, or returns a no-op
	 * limiter when all limits are disabled.
	 *
	 * @param limits
	 *            configured checkout limits
	 * @return a non-null {@link CheckoutLimiter}
	 */
	public static CheckoutLimiter Create(CheckoutLimits limits) {
		Objects.RequireNonNull<CheckoutLimits>(limits);
		return limits.IsUnlimited() ? NOOP : new CheckoutLimiter(limits);
	}

	/*
	 * Returns whether a positive byte limit is configured.
	 *
	 * @return {@code true} if a positive byte limit is configured
	 */
	public virtual bool HasByteLimit() {
		return maxBytes > 0L;
	}

	/*
	 * Records one file written during the checkout operation.
	 *
	 * @throws CheckoutLimitExceededException
	 *             if the configured file-count limit would be exceeded
	 */
	public virtual void RecordFile() {
		if (maxFiles > 0) {
			if (fileCount >= maxFiles) {
				throw new CheckoutLimiter.CheckoutLimitExceededException(CheckoutLimiter.CheckoutLimitExceededException.Reason.FILE_COUNT_EXCEEDED, maxFiles);
			}
			fileCount++;
		}
	}

	/*
	 * Verifies {@code bytes} fits in the remaining byte budget without
	 * debiting.
	 *
	 * @param bytes
	 *            non-negative number of bytes to check
	 * @throws CheckoutLimitExceededException
	 *             if {@code bytes} exceeds the remaining byte budget
	 * @throws IllegalArgumentException
	 *             if {@code bytes} is negative
	 */
	public virtual void CheckBytes(long bytes) {
		CheckNonNegative(bytes);
		if (maxBytes > 0L && bytes > maxBytes - usedBytes) {
			throw new CheckoutLimiter.CheckoutLimitExceededException(CheckoutLimiter.CheckoutLimitExceededException.Reason.BYTES_EXCEEDED, maxBytes);
		}
	}

	/*
	 * Charges {@code bytes} against the cumulative byte budget.
	 *
	 * @param bytes
	 *            non-negative number of bytes to charge
	 * @throws CheckoutLimitExceededException
	 *             if {@code bytes} exceeds the remaining byte budget
	 * @throws IllegalArgumentException
	 *             if {@code bytes} is negative
	 */
	public virtual void RecordBytes(long bytes) {
		CheckBytes(bytes);
		if (maxBytes > 0L) {
			usedBytes += bytes;
		}
	}

	/*
	 * Wraps {@code delegate} so every written byte permanently debits budget.
	 *
	 * @param delegate
	 *            output stream to wrap
	 * @return an {@link OutputStream} enforcing the byte budget, or
	 *         {@code delegate} when no byte limit is configured
	 */
	public virtual OutputStream WrapOutputStream(OutputStream @delegate) {
		Objects.RequireNonNull<OutputStream>(@delegate);
		return maxBytes <= 0L ? @delegate : new CheckoutLimiter.LimitingOutputStream(this, @delegate);
	}

	private static void CheckNonNegative(long bytes) {
		if (bytes < 0L) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().checkoutNegativeByteCount, Long.ValueOf(bytes)));
		}
	}

	internal sealed class NoopCheckoutLimiter : CheckoutLimiter {
		internal NoopCheckoutLimiter() : base(CheckoutLimits.UNLIMITED) {
		}

		public override bool HasByteLimit() {
			return false;
		}

		public override void RecordFile() {
			// No-op.
		}

		public override void CheckBytes(long bytes) {
			CheckoutLimiter.CheckNonNegative(bytes);
		}

		public override void RecordBytes(long bytes) {
			CheckoutLimiter.CheckNonNegative(bytes);
		}

		public override OutputStream WrapOutputStream(OutputStream @delegate) {
			return Objects.RequireNonNull<OutputStream>(@delegate);
		}
	}

	internal sealed class LimitingOutputStream : OutputStream {
		internal readonly OutputStream @delegate;

		internal LimitingOutputStream(CheckoutLimiter outer_, OutputStream @delegate) {
			this.outer_ = outer_;
			this.@delegate = @delegate;
		}

		public override void Write(int b) {
			outer_.RecordBytes(1L);
			@delegate.Write(b);
		}

		public override void Write(byte[] b, int off, int len) {
			Objects.CheckFromIndexSize(off, len, b.Length);
			if (len > 0) {
				outer_.RecordBytes(len);
				@delegate.Write(b, off, len);
			}
		}

		public override void Flush() {
			@delegate.Flush();
		}

		public override void Close() {
			@delegate.Close();
		}

		internal readonly CheckoutLimiter outer_;
	}
}
