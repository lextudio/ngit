/*
 * Copyright (C) 2026, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Dircache;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

public sealed class CheckoutLimits {
	private readonly long maxBytes;

	private readonly int maxFiles;

	public CheckoutLimits(long maxBytes, int maxFiles) {
		if (maxBytes < 0L) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().checkoutLimitMustBeNonNegative, "maxBytes", Long.ValueOf(maxBytes)));
			//$NON-NLS-1$
		}
		if (maxFiles < 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().checkoutLimitMustBeNonNegative, "maxFiles", Integer.ValueOf(maxFiles)));
			//$NON-NLS-1$
		}
		this.maxBytes = maxBytes;
		this.maxFiles = maxFiles;
	}

	/* No write limits on checkout operations. */
	public static readonly CheckoutLimits UNLIMITED = new CheckoutLimits(0L, 0);

	/*
	 * Returns a copy with the maximum bytes written during a single checkout
	 * operation.
	 *
	 * @param newMaxBytes
	 *            maximum bytes written ({@code 0} for unlimited)
	 * @return a new {@link CheckoutLimits} with the updated byte limit
	 * @throws IllegalArgumentException
	 *             if {@code newMaxBytes} is negative
	 */
	public CheckoutLimits WithMaxBytes(long newMaxBytes) {
		return new CheckoutLimits(newMaxBytes, maxFiles);
	}

	/*
	 * Returns a copy with the maximum files written during a single checkout
	 * operation.
	 *
	 * @param newMaxFiles
	 *            maximum files written ({@code 0} for unlimited)
	 * @return a new {@link CheckoutLimits} with the updated file-count limit
	 * @throws IllegalArgumentException
	 *             if {@code newMaxFiles} is negative
	 */
	public CheckoutLimits WithMaxFiles(int newMaxFiles) {
		return new CheckoutLimits(maxBytes, newMaxFiles);
	}

	/*
	 * Returns whether all limits are disabled.
	 *
	 * @return {@code true} if both byte and file-count limits are {@code 0}
	 */
	public bool IsUnlimited() {
		return maxBytes == 0L && maxFiles == 0;
	}

	/* @return maxBytes */
	public long MaxBytes() {
		return maxBytes;
	}

	/* @return maxFiles */
	public int MaxFiles() {
		return maxFiles;
	}

	public override bool Equals(object o) {
		if (!(o is CheckoutLimits)) {
			return false;
		}
		CheckoutLimits other = (CheckoutLimits)o;
		return true && Objects.Equals(maxBytes, other.maxBytes) && Objects.Equals(maxFiles, other.maxFiles);
	}

	public override int GetHashCode() {
		return Objects.Hash(maxBytes, maxFiles);
	}

	public override string ToString() {
		return "CheckoutLimits[" + "maxBytes=" + maxBytes + ", maxFiles=" + maxFiles + "]";
	}
}
