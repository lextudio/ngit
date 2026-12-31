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

	/// <summary>No write limits on checkout operations.</summary>
	[Sharpen.JavaName("UNLIMITED")] public static readonly CheckoutLimits Unlimited = new CheckoutLimits(0L, 0);

	/// <summary>
	/// Returns a copy with the maximum bytes written during a single checkout
	/// operation.
	/// </summary>
	/// <param name="newMaxBytes">maximum bytes written (<c>0</c> for unlimited)</param>
	/// <returns>a new <see cref="CheckoutLimits"/> with the updated byte limit</returns>
	/// <exception cref="System.ArgumentException">if <c>newMaxBytes</c> is negative</exception>
	public CheckoutLimits WithMaxBytes(long newMaxBytes) {
		return new CheckoutLimits(newMaxBytes, maxFiles);
	}

	/// <summary>
	/// Returns a copy with the maximum files written during a single checkout
	/// operation.
	/// </summary>
	/// <param name="newMaxFiles">maximum files written (<c>0</c> for unlimited)</param>
	/// <returns>a new <see cref="CheckoutLimits"/> with the updated file-count limit</returns>
	/// <exception cref="System.ArgumentException">if <c>newMaxFiles</c> is negative</exception>
	public CheckoutLimits WithMaxFiles(int newMaxFiles) {
		return new CheckoutLimits(maxBytes, newMaxFiles);
	}

	/// <summary>Returns whether all limits are disabled.</summary>
	/// <value><c>true</c> if both byte and file-count limits are <c>0</c></value>
	public bool IsUnlimited => maxBytes == 0L && maxFiles == 0;

	/// <returns>maxBytes</returns>
	public long MaxBytes() {
		return maxBytes;
	}

	/// <returns>maxFiles</returns>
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
