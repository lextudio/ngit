/*
 * Copyright (C) 2022, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Sha1;

using Sharpen;
using Constants = NGit.Constants;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;

/// <summary>
/// SHA1 implementation using native implementation from JDK. It doesn't support
/// collision detection but is faster than the pure Java implementation.
/// </summary>
internal class SHA1Native : SHA1 {
	private readonly MessageDigest md;

	internal SHA1Native() {
		md = Constants.NewMessageDigest();
	}

	public override void Update(byte b) {
		md.Update(b);
	}

	public override void Update(byte[] @in) {
		md.Update(@in);
	}

	public override void Update(byte[] @in, int p, int len) {
		md.Update(@in, p, len);
	}

	public override byte[] Digest() {
		return md.Digest();
	}

	public override ObjectId ToObjectId() {
		return ObjectId.FromRaw(md.Digest());
	}

	public override void Digest(MutableObjectId id) {
		id.FromRaw(md.Digest());
	}

	public override SHA1 Reset() {
		md.Reset();
		return this;
	}

	public override SHA1 SetDetectCollision(bool detect) {
		return this;
	}

	public override bool HasCollision() {
		return false;
	}
}
