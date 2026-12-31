/*
 * Copyright (C) 2023, SAP SE and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Io;

using Sharpen;
using Constants = NGit.Constants;

/// <summary>
/// Dummy message digest consisting of only null bytes with the length of an
/// ObjectId. This class can be used to skip computing a real digest.
/// </summary>
public sealed class NullMessageDigest : MessageDigest {
	private static readonly byte[] digest = new byte[Constants.ObjectIdLength];

	[Sharpen.JavaName("INSTANCE")] private static readonly NullMessageDigest Instance = new NullMessageDigest();

	/// <summary>Get the only instance of NullMessageDigest</summary>
	/// <returns>the only instance of NullMessageDigest</returns>
	public static MessageDigest GetInstance() {
		return Instance;
	}

	private NullMessageDigest() : base("null") {
		//$NON-NLS-1$
	}

	protected override void EngineUpdate(byte input) {
		// empty
	}

	protected override void EngineUpdate(byte[] input, int offset, int len) {
		// empty
	}

	protected override byte[] EngineDigest() {
		return digest;
	}

	protected override void EngineReset() {
		// empty
	}
}
