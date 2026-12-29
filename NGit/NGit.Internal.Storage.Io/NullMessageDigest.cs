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

/*
 * Dummy message digest consisting of only null bytes with the length of an
 * ObjectId. This class can be used to skip computing a real digest.
 */
public sealed class NullMessageDigest : MessageDigest {
	private static readonly byte[] digest = new byte[Constants.OBJECT_ID_LENGTH];

	private static readonly NullMessageDigest INSTANCE = new NullMessageDigest();

	/*
	 * Get the only instance of NullMessageDigest
	 *
	 * @return the only instance of NullMessageDigest
	 */
	public static MessageDigest GetInstance() {
		return INSTANCE;
	}

	private NullMessageDigest() : base("null") {
		//$NON-NLS-1$
	}

	protected internal override void EngineUpdate(byte input) {
		// empty
	}

	protected internal override void EngineUpdate(byte[] input, int offset, int len) {
		// empty
	}

	protected internal override byte[] EngineDigest() {
		return digest;
	}

	protected internal override void EngineReset() {
		// empty
	}
}
