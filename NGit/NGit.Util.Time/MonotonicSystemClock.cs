/*
 * Copyright (C) 2016, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Time;

using Sharpen;

/*
 * A {@link org.eclipse.jgit.util.time.MonotonicClock} based on
 * {@code System.currentTimeMillis}.
 *
 * @since 4.6
 */
public class MonotonicSystemClock : MonotonicClock {
	private static readonly AtomicLong before = new AtomicLong();

	private static long NowMicros() {
		long now = TimeUnit.MILLISECONDS.ToMicros(JavaSystem.CurrentTimeMillis());
		for (; ; ) {
			long o = before.Get();
			long n = JavaMath.Max(o + 1, now);
			if (before.CompareAndSet(o, n)) {
				return n;
			}
		}
	}

	internal sealed class ProposedTimestamp_1 : ProposedTimestamp {
		internal ProposedTimestamp_1(MonotonicSystemClock outer_, long val_u) {
			this.outer_ = outer_;
			this.val_u = val_u;
		}

		public override long Read(TimeUnit unit) {
			return unit.Convert(val_u, TimeUnit.MICROSECONDS);
		}

		public override void BlockUntil(Duration maxWait) {
			// Assume system clock never goes backwards.
		}

		internal readonly long val_u;

		internal readonly MonotonicSystemClock outer_;
	}

	public virtual ProposedTimestamp Propose() {
		long u = NowMicros();
		return new ProposedTimestamp_1(this, u);
	}
}
