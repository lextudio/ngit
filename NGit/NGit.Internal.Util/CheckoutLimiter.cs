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

/// <summary>Tracks cumulative byte and file-count write budgets for a single checkout.</summary>
public class CheckoutLimiter {
	/// <summary>
	/// Thrown when a checkout operation exceeds configured per-operation write
	/// limits.
	/// </summary>
	public class CheckoutLimitExceededException : System.IO.IOException {
		/// <summary>Which configured checkout write limit was exceeded.</summary>
		public class Reason : Sharpen.Enum {
			/// <summary>Per-operation checkout byte write limit exceeded.</summary>
			[Sharpen.JavaName("BYTES_EXCEEDED")] public static readonly Reason BytesExceeded = (Reason)new Reason().Init("BYTES_EXCEEDED", 0);

			/// <summary>Per-operation checkout file write count limit exceeded.</summary>
			[Sharpen.JavaName("FILE_COUNT_EXCEEDED")] public static readonly Reason FileCountExceeded = (Reason)new Reason().Init("FILE_COUNT_EXCEEDED", 1);

			private static readonly Reason[] values_ = { BytesExceeded, FileCountExceeded };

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

		/// <summary>Returns which configured checkout write limit was exceeded.</summary>
		/// <returns>the exceeded limit reason</returns>
		public virtual CheckoutLimiter.CheckoutLimitExceededException.Reason GetReason() {
			return reason;
		}

		/// <summary>Returns the configured limit value that was exceeded.</summary>
		/// <value>the configured byte or file-count limit</value>
		public virtual long Limit => limit;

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

	[Sharpen.JavaName("NOOP")] private static readonly CheckoutLimiter Noop = new CheckoutLimiter.NoopCheckoutLimiter();

	private readonly long maxBytes;

	private readonly int maxFiles;

	private long usedBytes;

	private int fileCount;

	internal CheckoutLimiter(CheckoutLimits limits) {
		this.maxBytes = limits.MaxBytes();
		this.maxFiles = limits.MaxFiles();
	}

	/// <summary>
	/// Creates a fresh limiter for the given checkout limits, or returns a no-op
	/// limiter when all limits are disabled.
	/// </summary>
	/// <param name="limits">configured checkout limits</param>
	/// <returns>a non-null <see cref="CheckoutLimiter"/></returns>
	public static CheckoutLimiter Create(CheckoutLimits limits) {
		Objects.RequireNonNull<CheckoutLimits>(limits);
		return limits.IsUnlimited ? Noop : new CheckoutLimiter(limits);
	}

	/// <summary>Returns whether a positive byte limit is configured.</summary>
	/// <returns><c>true</c> if a positive byte limit is configured</returns>
	public virtual bool HasByteLimit() {
		return maxBytes > 0L;
	}

	/// <summary>Records one file written during the checkout operation.</summary>
	/// <exception cref="CheckoutLimiter.CheckoutLimitExceededException">if the configured file-count limit would be exceeded</exception>
	public virtual void RecordFile() {
		if (maxFiles > 0) {
			if (fileCount >= maxFiles) {
				throw new CheckoutLimiter.CheckoutLimitExceededException(CheckoutLimiter.CheckoutLimitExceededException.Reason.FileCountExceeded, maxFiles);
			}
			fileCount++;
		}
	}

	/// <summary>
	/// Verifies <c>bytes</c> fits in the remaining byte budget without
	/// debiting.
	/// </summary>
	/// <param name="bytes">non-negative number of bytes to check</param>
	/// <exception cref="CheckoutLimiter.CheckoutLimitExceededException">if <c>bytes</c> exceeds the remaining byte budget</exception>
	/// <exception cref="System.ArgumentException">if <c>bytes</c> is negative</exception>
	public virtual void CheckBytes(long bytes) {
		CheckNonNegative(bytes);
		if (maxBytes > 0L && bytes > maxBytes - usedBytes) {
			throw new CheckoutLimiter.CheckoutLimitExceededException(CheckoutLimiter.CheckoutLimitExceededException.Reason.BytesExceeded, maxBytes);
		}
	}

	/// <summary>Charges <c>bytes</c> against the cumulative byte budget.</summary>
	/// <param name="bytes">non-negative number of bytes to charge</param>
	/// <exception cref="CheckoutLimiter.CheckoutLimitExceededException">if <c>bytes</c> exceeds the remaining byte budget</exception>
	/// <exception cref="System.ArgumentException">if <c>bytes</c> is negative</exception>
	public virtual void RecordBytes(long bytes) {
		CheckBytes(bytes);
		if (maxBytes > 0L) {
			usedBytes += bytes;
		}
	}

	/// <summary>Wraps <c>delegate</c> so every written byte permanently debits budget.</summary>
	/// <param name="delegate">output stream to wrap</param>
	/// <returns>
	/// an <c>OutputStream</c> enforcing the byte budget, or
	///         <c>delegate</c> when no byte limit is configured
	/// </returns>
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
		internal NoopCheckoutLimiter() : base(CheckoutLimits.Unlimited) {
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
