/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Sha1;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using MutableObjectId = NGit.MutableObjectId;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using SystemReader = NGit.Util.SystemReader;

/// <summary>Pure Java implementation of SHA-1 from FIPS 180-1 / RFC 3174.</summary>
/// <remarks>
/// <para>
/// See <see href="https://tools.ietf.org/html/rfc3174">RFC 3174</see>.
/// </para><para>
/// Unlike MessageDigest, this implementation includes the algorithm used by
/// <c>sha1dc</c> to detect cryptanalytic collision attacks against SHA-1, such
/// as the one used by <see href="https://shattered.it/">SHAttered</see>. See
/// <see href="https://github.com/cr-marcstevens/sha1collisiondetection">
/// sha1collisiondetection</see> for more information.
/// </para><para>
/// When detectCollision is true (default), this implementation throws
/// <see cref="Sha1CollisionException"/> from any digest
/// method if a potential collision was detected.</para>
/// </remarks>
internal class SHA1Java : SHA1 {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log;

	[Sharpen.JavaName("DETECT_COLLISIONS")] private static readonly bool DetectCollisions;

	private readonly SHA1Java.State h = new SHA1Java.State();

	private readonly int[] w = new int[80];

	/// <summary>Buffer to accumulate partial blocks to 64 byte alignment.</summary>
	private readonly byte[] buffer = new byte[64];

	/// <summary>Total number of bytes in the message.</summary>
	private long length;

	private bool detectCollision = DetectCollisions;

	private bool foundCollision;

	private readonly int[] w2 = new int[80];

	private readonly SHA1Java.State state58 = new SHA1Java.State();

	private readonly SHA1Java.State state65 = new SHA1Java.State();

	private readonly SHA1Java.State hIn = new SHA1Java.State();

	private readonly SHA1Java.State hTmp = new SHA1Java.State();

	internal SHA1Java() {
		h.Init();
	}

	/// <summary>Enable likely collision detection.</summary>
	/// <param name="detect">a boolean.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// Default is <c>true</c>.
	/// </para><para>
	/// May also be set by system property:
	/// <c>-Dorg.eclipse.jgit.util.sha1.detectCollision=true</c>.</para>
	/// </remarks>
	public override SHA1 SetDetectCollision(bool detect) {
		detectCollision = detect;
		return this;
	}

	/// <summary>Update the digest computation by adding a byte.</summary>
	/// <param name="b">a byte.</param>
	public override void Update(byte b) {
		int bufferLen = (int)(length & 63);
		length++;
		buffer[bufferLen] = b;
		if (bufferLen == 63) {
			Compress(buffer, 0);
		}
	}

	/// <summary>Update the digest computation by adding bytes to the message.</summary>
	/// <param name="in">input array of bytes.</param>
	public override void Update(byte[] @in) {
		Update(@in, 0, @in.Length);
	}

	/// <summary>Update the digest computation by adding bytes to the message.</summary>
	/// <param name="in">input array of bytes.</param>
	/// <param name="p">offset to start at from <c>in</c>.</param>
	/// <param name="len">number of bytes to hash.</param>
	public override void Update(byte[] @in, int p, int len) {
		// SHA-1 compress can only process whole 64 byte blocks.
		// Hold partial updates in buffer, whose length is the low bits.
		int bufferLen = (int)(length & 63);
		length += len;
		if (bufferLen > 0) {
			int n = JavaMath.Min(64 - bufferLen, len);
			JavaSystem.Arraycopy(@in, p, buffer, bufferLen, n);
			p += n;
			len -= n;
			if (bufferLen + n < 64) {
				return;
			}
			Compress(buffer, 0);
		}
		while (len >= 64) {
			Compress(@in, p);
			p += 64;
			len -= 64;
		}
		if (len > 0) {
			JavaSystem.Arraycopy(@in, p, buffer, 0, len);
		}
	}

	private void Compress(byte[] block, int p) {
		InitBlock(block, p);
		int ubcDvMask = detectCollision ? UbcCheck.Check(w) : 0;
		Compress();
		while (ubcDvMask != 0) {
			int b = Integer.NumberOfTrailingZeros(Integer.LowestOneBit(ubcDvMask));
			UbcCheck.DvInfo dv = UbcCheck.Dv[b];
			for (int i = 0; i < 80; i++) {
				w2[i] = w[i] ^ dv.dm[i];
			}
			Recompress(dv.testt);
			if (Eq(hTmp, h)) {
				foundCollision = true;
				break;
			}
			ubcDvMask &= ~(1 << b);
		}
	}

	private void InitBlock(byte[] block, int p) {
		for (int t = 0; t < 16; t++) {
			w[t] = NB.DecodeInt32(block, p + (t << 2));
		}
		// RFC 3174 6.1.b, extend state vector to 80 words.
		for (int t = 16; t < 80; t++) {
			int x = w[t - 3] ^ w[t - 8] ^ w[t - 14] ^ w[t - 16];
			w[t] = Integer.RotateLeft(x, 1);
			// S^1(...)
		}
	}

	private void Compress() {
		// Method 1 from RFC 3174 section 6.1.
		// Method 2 (circular queue of 16 words) is slower.
		int a = h.a;
		int b = h.b;
		int c = h.c;
		int d = h.d;
		int e = h.e;
		// @formatter:off
		e += S1(a, b, c, d, w[0]);
		b = Integer.RotateLeft(b, 30);
		d += S1(e, a, b, c, w[1]);
		a = Integer.RotateLeft(a, 30);
		c += S1(d, e, a, b, w[2]);
		e = Integer.RotateLeft(e, 30);
		b += S1(c, d, e, a, w[3]);
		d = Integer.RotateLeft(d, 30);
		a += S1(b, c, d, e, w[4]);
		c = Integer.RotateLeft(c, 30);
		e += S1(a, b, c, d, w[5]);
		b = Integer.RotateLeft(b, 30);
		d += S1(e, a, b, c, w[6]);
		a = Integer.RotateLeft(a, 30);
		c += S1(d, e, a, b, w[7]);
		e = Integer.RotateLeft(e, 30);
		b += S1(c, d, e, a, w[8]);
		d = Integer.RotateLeft(d, 30);
		a += S1(b, c, d, e, w[9]);
		c = Integer.RotateLeft(c, 30);
		e += S1(a, b, c, d, w[10]);
		b = Integer.RotateLeft(b, 30);
		d += S1(e, a, b, c, w[11]);
		a = Integer.RotateLeft(a, 30);
		c += S1(d, e, a, b, w[12]);
		e = Integer.RotateLeft(e, 30);
		b += S1(c, d, e, a, w[13]);
		d = Integer.RotateLeft(d, 30);
		a += S1(b, c, d, e, w[14]);
		c = Integer.RotateLeft(c, 30);
		e += S1(a, b, c, d, w[15]);
		b = Integer.RotateLeft(b, 30);
		d += S1(e, a, b, c, w[16]);
		a = Integer.RotateLeft(a, 30);
		c += S1(d, e, a, b, w[17]);
		e = Integer.RotateLeft(e, 30);
		b += S1(c, d, e, a, w[18]);
		d = Integer.RotateLeft(d, 30);
		a += S1(b, c, d, e, w[19]);
		c = Integer.RotateLeft(c, 30);
		e += S2(a, b, c, d, w[20]);
		b = Integer.RotateLeft(b, 30);
		d += S2(e, a, b, c, w[21]);
		a = Integer.RotateLeft(a, 30);
		c += S2(d, e, a, b, w[22]);
		e = Integer.RotateLeft(e, 30);
		b += S2(c, d, e, a, w[23]);
		d = Integer.RotateLeft(d, 30);
		a += S2(b, c, d, e, w[24]);
		c = Integer.RotateLeft(c, 30);
		e += S2(a, b, c, d, w[25]);
		b = Integer.RotateLeft(b, 30);
		d += S2(e, a, b, c, w[26]);
		a = Integer.RotateLeft(a, 30);
		c += S2(d, e, a, b, w[27]);
		e = Integer.RotateLeft(e, 30);
		b += S2(c, d, e, a, w[28]);
		d = Integer.RotateLeft(d, 30);
		a += S2(b, c, d, e, w[29]);
		c = Integer.RotateLeft(c, 30);
		e += S2(a, b, c, d, w[30]);
		b = Integer.RotateLeft(b, 30);
		d += S2(e, a, b, c, w[31]);
		a = Integer.RotateLeft(a, 30);
		c += S2(d, e, a, b, w[32]);
		e = Integer.RotateLeft(e, 30);
		b += S2(c, d, e, a, w[33]);
		d = Integer.RotateLeft(d, 30);
		a += S2(b, c, d, e, w[34]);
		c = Integer.RotateLeft(c, 30);
		e += S2(a, b, c, d, w[35]);
		b = Integer.RotateLeft(b, 30);
		d += S2(e, a, b, c, w[36]);
		a = Integer.RotateLeft(a, 30);
		c += S2(d, e, a, b, w[37]);
		e = Integer.RotateLeft(e, 30);
		b += S2(c, d, e, a, w[38]);
		d = Integer.RotateLeft(d, 30);
		a += S2(b, c, d, e, w[39]);
		c = Integer.RotateLeft(c, 30);
		e += S3(a, b, c, d, w[40]);
		b = Integer.RotateLeft(b, 30);
		d += S3(e, a, b, c, w[41]);
		a = Integer.RotateLeft(a, 30);
		c += S3(d, e, a, b, w[42]);
		e = Integer.RotateLeft(e, 30);
		b += S3(c, d, e, a, w[43]);
		d = Integer.RotateLeft(d, 30);
		a += S3(b, c, d, e, w[44]);
		c = Integer.RotateLeft(c, 30);
		e += S3(a, b, c, d, w[45]);
		b = Integer.RotateLeft(b, 30);
		d += S3(e, a, b, c, w[46]);
		a = Integer.RotateLeft(a, 30);
		c += S3(d, e, a, b, w[47]);
		e = Integer.RotateLeft(e, 30);
		b += S3(c, d, e, a, w[48]);
		d = Integer.RotateLeft(d, 30);
		a += S3(b, c, d, e, w[49]);
		c = Integer.RotateLeft(c, 30);
		e += S3(a, b, c, d, w[50]);
		b = Integer.RotateLeft(b, 30);
		d += S3(e, a, b, c, w[51]);
		a = Integer.RotateLeft(a, 30);
		c += S3(d, e, a, b, w[52]);
		e = Integer.RotateLeft(e, 30);
		b += S3(c, d, e, a, w[53]);
		d = Integer.RotateLeft(d, 30);
		a += S3(b, c, d, e, w[54]);
		c = Integer.RotateLeft(c, 30);
		e += S3(a, b, c, d, w[55]);
		b = Integer.RotateLeft(b, 30);
		d += S3(e, a, b, c, w[56]);
		a = Integer.RotateLeft(a, 30);
		c += S3(d, e, a, b, w[57]);
		e = Integer.RotateLeft(e, 30);
		state58.Save(a, b, c, d, e);
		b += S3(c, d, e, a, w[58]);
		d = Integer.RotateLeft(d, 30);
		a += S3(b, c, d, e, w[59]);
		c = Integer.RotateLeft(c, 30);
		e += S4(a, b, c, d, w[60]);
		b = Integer.RotateLeft(b, 30);
		d += S4(e, a, b, c, w[61]);
		a = Integer.RotateLeft(a, 30);
		c += S4(d, e, a, b, w[62]);
		e = Integer.RotateLeft(e, 30);
		b += S4(c, d, e, a, w[63]);
		d = Integer.RotateLeft(d, 30);
		a += S4(b, c, d, e, w[64]);
		c = Integer.RotateLeft(c, 30);
		state65.Save(a, b, c, d, e);
		e += S4(a, b, c, d, w[65]);
		b = Integer.RotateLeft(b, 30);
		d += S4(e, a, b, c, w[66]);
		a = Integer.RotateLeft(a, 30);
		c += S4(d, e, a, b, w[67]);
		e = Integer.RotateLeft(e, 30);
		b += S4(c, d, e, a, w[68]);
		d = Integer.RotateLeft(d, 30);
		a += S4(b, c, d, e, w[69]);
		c = Integer.RotateLeft(c, 30);
		e += S4(a, b, c, d, w[70]);
		b = Integer.RotateLeft(b, 30);
		d += S4(e, a, b, c, w[71]);
		a = Integer.RotateLeft(a, 30);
		c += S4(d, e, a, b, w[72]);
		e = Integer.RotateLeft(e, 30);
		b += S4(c, d, e, a, w[73]);
		d = Integer.RotateLeft(d, 30);
		a += S4(b, c, d, e, w[74]);
		c = Integer.RotateLeft(c, 30);
		e += S4(a, b, c, d, w[75]);
		b = Integer.RotateLeft(b, 30);
		d += S4(e, a, b, c, w[76]);
		a = Integer.RotateLeft(a, 30);
		c += S4(d, e, a, b, w[77]);
		e = Integer.RotateLeft(e, 30);
		b += S4(c, d, e, a, w[78]);
		d = Integer.RotateLeft(d, 30);
		a += S4(b, c, d, e, w[79]);
		c = Integer.RotateLeft(c, 30);
		// @formatter:on
		h.Save(h.a + a, h.b + b, h.c + c, h.d + d, h.e + e);
	}

	private void Recompress(int t) {
		SHA1Java.State s;
		switch (t) {
		case 58:
			s = state58;
			break;
		case 65:
			s = state65;
			break;
		default:
			throw new System.InvalidOperationException();
		}
		int a = s.a;
		int b = s.b;
		int c = s.c;
		int d = s.d;
		int e = s.e;
		// @formatter:off
		if (t == 65) {
			{
				c = Integer.RotateRight(c, 30);
				a -= S4(b, c, d, e, w2[64]);
			}
			{
				d = Integer.RotateRight(d, 30);
				b -= S4(c, d, e, a, w2[63]);
			}
			{
				e = Integer.RotateRight(e, 30);
				c -= S4(d, e, a, b, w2[62]);
			}
			{
				a = Integer.RotateRight(a, 30);
				d -= S4(e, a, b, c, w2[61]);
			}
			{
				b = Integer.RotateRight(b, 30);
				e -= S4(a, b, c, d, w2[60]);
			}
			{
				c = Integer.RotateRight(c, 30);
				a -= S3(b, c, d, e, w2[59]);
			}
			{
				d = Integer.RotateRight(d, 30);
				b -= S3(c, d, e, a, w2[58]);
			}
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S3(d, e, a, b, w2[57]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S3(e, a, b, c, w2[56]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S3(a, b, c, d, w2[55]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S3(b, c, d, e, w2[54]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S3(c, d, e, a, w2[53]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S3(d, e, a, b, w2[52]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S3(e, a, b, c, w2[51]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S3(a, b, c, d, w2[50]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S3(b, c, d, e, w2[49]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S3(c, d, e, a, w2[48]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S3(d, e, a, b, w2[47]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S3(e, a, b, c, w2[46]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S3(a, b, c, d, w2[45]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S3(b, c, d, e, w2[44]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S3(c, d, e, a, w2[43]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S3(d, e, a, b, w2[42]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S3(e, a, b, c, w2[41]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S3(a, b, c, d, w2[40]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S2(b, c, d, e, w2[39]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S2(c, d, e, a, w2[38]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S2(d, e, a, b, w2[37]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S2(e, a, b, c, w2[36]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S2(a, b, c, d, w2[35]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S2(b, c, d, e, w2[34]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S2(c, d, e, a, w2[33]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S2(d, e, a, b, w2[32]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S2(e, a, b, c, w2[31]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S2(a, b, c, d, w2[30]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S2(b, c, d, e, w2[29]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S2(c, d, e, a, w2[28]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S2(d, e, a, b, w2[27]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S2(e, a, b, c, w2[26]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S2(a, b, c, d, w2[25]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S2(b, c, d, e, w2[24]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S2(c, d, e, a, w2[23]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S2(d, e, a, b, w2[22]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S2(e, a, b, c, w2[21]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S2(a, b, c, d, w2[20]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S1(b, c, d, e, w2[19]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S1(c, d, e, a, w2[18]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S1(d, e, a, b, w2[17]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S1(e, a, b, c, w2[16]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S1(a, b, c, d, w2[15]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S1(b, c, d, e, w2[14]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S1(c, d, e, a, w2[13]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S1(d, e, a, b, w2[12]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S1(e, a, b, c, w2[11]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S1(a, b, c, d, w2[10]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S1(b, c, d, e, w2[9]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S1(c, d, e, a, w2[8]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S1(d, e, a, b, w2[7]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S1(e, a, b, c, w2[6]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S1(a, b, c, d, w2[5]);
		}
		{
			c = Integer.RotateRight(c, 30);
			a -= S1(b, c, d, e, w2[4]);
		}
		{
			d = Integer.RotateRight(d, 30);
			b -= S1(c, d, e, a, w2[3]);
		}
		{
			e = Integer.RotateRight(e, 30);
			c -= S1(d, e, a, b, w2[2]);
		}
		{
			a = Integer.RotateRight(a, 30);
			d -= S1(e, a, b, c, w2[1]);
		}
		{
			b = Integer.RotateRight(b, 30);
			e -= S1(a, b, c, d, w2[0]);
		}
		hIn.Save(a, b, c, d, e);
		a = s.a;
		b = s.b;
		c = s.c;
		d = s.d;
		e = s.e;
		if (t == 58) {
			{
				b += S3(c, d, e, a, w2[58]);
				d = Integer.RotateLeft(d, 30);
			}
			{
				a += S3(b, c, d, e, w2[59]);
				c = Integer.RotateLeft(c, 30);
			}
			{
				e += S4(a, b, c, d, w2[60]);
				b = Integer.RotateLeft(b, 30);
			}
			{
				d += S4(e, a, b, c, w2[61]);
				a = Integer.RotateLeft(a, 30);
			}
			{
				c += S4(d, e, a, b, w2[62]);
				e = Integer.RotateLeft(e, 30);
			}
			{
				b += S4(c, d, e, a, w2[63]);
				d = Integer.RotateLeft(d, 30);
			}
			{
				a += S4(b, c, d, e, w2[64]);
				c = Integer.RotateLeft(c, 30);
			}
		}
		{
			e += S4(a, b, c, d, w2[65]);
			b = Integer.RotateLeft(b, 30);
		}
		{
			d += S4(e, a, b, c, w2[66]);
			a = Integer.RotateLeft(a, 30);
		}
		{
			c += S4(d, e, a, b, w2[67]);
			e = Integer.RotateLeft(e, 30);
		}
		{
			b += S4(c, d, e, a, w2[68]);
			d = Integer.RotateLeft(d, 30);
		}
		{
			a += S4(b, c, d, e, w2[69]);
			c = Integer.RotateLeft(c, 30);
		}
		{
			e += S4(a, b, c, d, w2[70]);
			b = Integer.RotateLeft(b, 30);
		}
		{
			d += S4(e, a, b, c, w2[71]);
			a = Integer.RotateLeft(a, 30);
		}
		{
			c += S4(d, e, a, b, w2[72]);
			e = Integer.RotateLeft(e, 30);
		}
		{
			b += S4(c, d, e, a, w2[73]);
			d = Integer.RotateLeft(d, 30);
		}
		{
			a += S4(b, c, d, e, w2[74]);
			c = Integer.RotateLeft(c, 30);
		}
		{
			e += S4(a, b, c, d, w2[75]);
			b = Integer.RotateLeft(b, 30);
		}
		{
			d += S4(e, a, b, c, w2[76]);
			a = Integer.RotateLeft(a, 30);
		}
		{
			c += S4(d, e, a, b, w2[77]);
			e = Integer.RotateLeft(e, 30);
		}
		{
			b += S4(c, d, e, a, w2[78]);
			d = Integer.RotateLeft(d, 30);
		}
		{
			a += S4(b, c, d, e, w2[79]);
			c = Integer.RotateLeft(c, 30);
		}
		// @formatter:on
		hTmp.Save(hIn.a + a, hIn.b + b, hIn.c + c, hIn.d + d, hIn.e + e);
	}

	private static int S1(int a, int b, int c, int d, int w_t) {
		return Integer.RotateLeft(a, 5) + ((b & c) | (~b & d)) + 0x5A827999 + w_t;
	}

	private static int S2(int a, int b, int c, int d, int w_t) {
		return Integer.RotateLeft(a, 5) + (b ^ c ^ d) + 0x6ED9EBA1 + w_t;
	}

	private static int S3(int a, int b, int c, int d, int w_t) {
		return Integer.RotateLeft(a, 5) + ((b & c) | (b & d) | (c & d)) + unchecked((int)0x8F1BBCDC) + w_t;
	}

	private static int S4(int a, int b, int c, int d, int w_t) {
		return Integer.RotateLeft(a, 5) + (b ^ c ^ d) + unchecked((int)0xCA62C1D6) + w_t;
	}

	private static bool Eq(SHA1Java.State q, SHA1Java.State r) {
		return q.a == r.a && q.b == r.b && q.c == r.c && q.d == r.d && q.e == r.e;
	}

	private void Finish() {
		int bufferLen = (int)(length & 63);
		if (bufferLen > 55) {
			// Last block is too small; pad, compress, pad another block.
			buffer[bufferLen++] = unchecked((byte)(0x80));
			Arrays.Fill(buffer, bufferLen, 64, unchecked((byte)(0)));
			Compress(buffer, 0);
			Arrays.Fill(buffer, 0, 56, unchecked((byte)(0)));
		}
		else {
			// Last block can hold padding and length.
			buffer[bufferLen++] = unchecked((byte)(0x80));
			Arrays.Fill(buffer, bufferLen, 56, unchecked((byte)(0)));
		}
		// SHA-1 appends the length of the message in bits after the
		// padding block (above). Here length is in bytes. Multiply by
		// 8 by shifting by 3 as part of storing the 64 bit byte length
		// into the two words expected in the trailer.
		NB.EncodeInt32(buffer, 56, (int)(length >>> (32 - 3)));
		NB.EncodeInt32(buffer, 60, (int)(length << 3));
		Compress(buffer, 0);
		if (foundCollision) {
			ObjectId id = h.ToObjectId();
			Log.Warn(MessageFormat.Format(JGitText.Get().sha1CollisionDetected, id.Name()));
			throw new Sha1CollisionException(id);
		}
	}

	/// <summary>Finish the digest and return the resulting hash.</summary>
	/// <returns>the bytes for the resulting hash.</returns>
	/// <exception cref="Sha1CollisionException">if a collision was detected and safeHash is false.</exception>
	/// <remarks>Once <c>digest()</c> is called, this instance should be discarded.</remarks>
	public override byte[] Digest() {
		Finish();
		byte[] b = new byte[20];
		NB.EncodeInt32(b, 0, h.a);
		NB.EncodeInt32(b, 4, h.b);
		NB.EncodeInt32(b, 8, h.c);
		NB.EncodeInt32(b, 12, h.d);
		NB.EncodeInt32(b, 16, h.e);
		return b;
	}

	/// <summary>Finish the digest and return the resulting hash.</summary>
	/// <returns>the ObjectId for the resulting hash.</returns>
	/// <exception cref="Sha1CollisionException">if a collision was detected and safeHash is false.</exception>
	/// <remarks>Once <c>digest()</c> is called, this instance should be discarded.</remarks>
	public override ObjectId ToObjectId() {
		Finish();
		return h.ToObjectId();
	}

	/// <summary>Finish the digest and return the resulting hash.</summary>
	/// <param name="id">destination to copy the digest to.</param>
	/// <exception cref="Sha1CollisionException">if a collision was detected and safeHash is false.</exception>
	/// <remarks>Once <c>digest()</c> is called, this instance should be discarded.</remarks>
	public override void Digest(MutableObjectId id) {
		Finish();
		id.Set(h.a, h.b, h.c, h.d, h.e);
	}

	/// <summary>Check if a collision was detected.</summary>
	/// <returns><c>true</c> if a likely collision was detected.</returns>
	/// <remarks>
	/// This method only returns an accurate result after the digest was obtained
	/// through <see cref="SHA1Java.Digest"/>, <see cref="SHA1Java.Digest"/> or
	/// <see cref="SHA1Java.ToObjectId"/>, as the hashing function must finish processing to
	/// know the final state.
	/// </remarks>
	public override bool HasCollision() {
		return foundCollision;
	}

	/// <summary>Reset this instance to compute another hash.</summary>
	/// <returns><c>this</c>.</returns>
	public override SHA1 Reset() {
		h.Init();
		length = 0;
		foundCollision = false;
		return this;
	}

	internal sealed class State {
		internal int a;

		internal int b;

		internal int c;

		internal int d;

		internal int e;

		internal void Init() {
			// Magic initialization constants defined by FIPS180.
			Save(0x67452301, unchecked((int)0xEFCDAB89), unchecked((int)0x98BADCFE), 0x10325476, unchecked((int)0xC3D2E1F0));
		}

		internal void Save(int a1, int b1, int c1, int d1, int e1) {
			a = a1;
			b = b1;
			c = c1;
			d = d1;
			e = e1;
		}

		internal ObjectId ToObjectId() {
			return new ObjectId(a, b, c, d, e);
		}
	}

	static SHA1Java() {
		Log = LoggerFactory.GetLogger(typeof(SHA1Java));
		{
			SystemReader sr = SystemReader.GetInstance();
			string v = sr.GetProperty("org.eclipse.jgit.util.sha1.detectCollision");
			//$NON-NLS-1$
			DetectCollisions = v != null ? Boolean.ParseBoolean(v) : true;
		}
	}
}
