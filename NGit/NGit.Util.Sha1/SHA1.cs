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
using ConfigConstants = NGit.ConfigConstants;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using SystemReader = NGit.Util.SystemReader;

/// <summary>
/// SHA-1 interface from FIPS 180-1 / RFC 3174 with optional collision detection.
/// Some implementations may not support collision detection.
/// </summary>
/// <remarks>See <see href="https://tools.ietf.org/html/rfc3174">RFC 3174</see>.</remarks>
public abstract class SHA1 {
	/// <summary>SHA1 implementations available in JGit</summary>
	public class Sha1Implementation : Sharpen.Enum {
		/// <summary><see cref="SHA1Java"/> implemented in Java, supports collision detection.</summary>
		[Sharpen.JavaName("JAVA")] public static readonly Sha1Implementation Java = (Sha1Implementation)new Sha1Implementation(typeof(SHA1Java)).Init("JAVA", 0);

		/// <summary>Native implementation based on JDK's <c>MessageDigest</c>.</summary>
		[Sharpen.JavaName("JDKNATIVE")] public static readonly Sha1Implementation Jdknative = (Sha1Implementation)new Sha1Implementation(typeof(SHA1Native)).Init("JDKNATIVE", 1);

		private static readonly Sha1Implementation[] values_ = { Java, Jdknative };

		public static Sha1Implementation[] Values() {
			return (Sha1Implementation[])values_.Clone();
		}

		public static Sha1Implementation ValueOf(string name) {
			return (Sha1Implementation)Sharpen.Enum.ValueOf(typeof(Sha1Implementation), name);
		}

		internal readonly string implClassName;

		internal Sha1Implementation(System.Type implClass) {
			this.implClassName = implClass.GetName();
		}

		public override string ToString() {
			return implClassName;
		}
	}

	private static readonly SHA1.Sha1Implementation SHA1_IMPLEMENTATION = FromConfig();

	private static SHA1.Sha1Implementation FromConfig() {
		try {
			return SystemReader.GetInstance().UserConfig.GetEnum<SHA1.Sha1Implementation>(ConfigConstants.ConfigCoreSection, null, ConfigConstants.Sha1Implementation, SHA1.Sha1Implementation.Java);
		}
		catch (ConfigInvalidException e) {
			return SHA1.Sha1Implementation.Java;
		}
		catch (System.IO.IOException e) {
			return SHA1.Sha1Implementation.Java;
		}
	}

	private static SHA1.Sha1Implementation GetImplementation() {
		string fromSystemProperty = JavaSystem.GetProperty("org.eclipse.jgit.util.sha1.implementation");
		//$NON-NLS-1$
		if (fromSystemProperty == null) {
			return SHA1_IMPLEMENTATION;
		}
		if (fromSystemProperty.EqualsIgnoreCase(SHA1.Sha1Implementation.Java.Name())) {
			return SHA1.Sha1Implementation.Java;
		}
		if (fromSystemProperty.EqualsIgnoreCase(SHA1.Sha1Implementation.Jdknative.Name())) {
			return SHA1.Sha1Implementation.Jdknative;
		}
		return SHA1_IMPLEMENTATION;
	}

	/// <summary>Create a new context to compute a SHA-1 hash of data.</summary>
	/// <returns>a new context to compute a SHA-1 hash of data.</returns>
	/// <remarks>
	/// If <c>core.sha1Implementation = jdkNative</c> in the user level global
	/// git configuration or the system property
	/// <c>org.eclipse.jgit.util.sha1.implementation = jdkNative</c> it will
	/// create an object using the implementation in the JDK. If both are set the
	/// system property takes precedence. Otherwise the pure Java implementation
	/// will be used which supports collision detection but is slower.
	/// </remarks>
	public static SHA1 NewInstance() {
		if (GetImplementation() == SHA1.Sha1Implementation.Jdknative) {
			return new SHA1Native();
		}
		return new SHA1Java();
	}

	/// <summary>Update the digest computation by adding a byte.</summary>
	/// <param name="b">a byte.</param>
	public abstract void Update(byte b);

	/// <summary>Update the digest computation by adding bytes to the message.</summary>
	/// <param name="in">input array of bytes.</param>
	public abstract void Update(byte[] @in);

	/// <summary>Update the digest computation by adding bytes to the message.</summary>
	/// <param name="in">input array of bytes.</param>
	/// <param name="p">offset to start at from <c>in</c>.</param>
	/// <param name="len">number of bytes to hash.</param>
	public abstract void Update(byte[] @in, int p, int len);

	/// <summary>Finish the digest and return the resulting hash.</summary>
	/// <returns>the bytes for the resulting hash.</returns>
	/// <exception cref="Sha1CollisionException">if a collision was detected and safeHash is false.</exception>
	/// <remarks>Once <c>digest()</c> is called, this instance should be discarded.</remarks>
	public abstract byte[] Digest();

	/// <summary>Finish the digest and return the resulting hash.</summary>
	/// <returns>the ObjectId for the resulting hash.</returns>
	/// <exception cref="Sha1CollisionException">if a collision was detected and safeHash is false.</exception>
	/// <remarks>Once <c>digest()</c> is called, this instance should be discarded.</remarks>
	public abstract ObjectId ToObjectId();

	/// <summary>Finish the digest and return the resulting hash.</summary>
	/// <param name="id">destination to copy the digest to.</param>
	/// <exception cref="Sha1CollisionException">if a collision was detected and safeHash is false.</exception>
	/// <remarks>Once <c>digest()</c> is called, this instance should be discarded.</remarks>
	public abstract void Digest(MutableObjectId id);

	/// <summary>Reset this instance to compute another hash.</summary>
	/// <returns><c>this</c>.</returns>
	public abstract SHA1 Reset();

	/// <summary>Enable likely collision detection.</summary>
	/// <param name="detect">a boolean.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// Default for implementations supporting collision detection is
	/// <c>true</c>.
	/// </para><para>
	/// Implementations not supporting collision detection ignore calls to this
	/// method.</para>
	/// </remarks>
	public abstract SHA1 SetDetectCollision(bool detect);

	/// <summary>
	/// Check if a collision was detected. This method only returns an accurate
	/// result after the digest was obtained through <see cref="SHA1.Digest"/>,
	/// <see cref="SHA1.Digest"/> or <see cref="SHA1.ToObjectId"/>, as the hashing
	/// function must finish processing to know the final state.
	/// </summary>
	/// <returns><c>true</c> if a likely collision was detected.</returns>
	/// <remarks>
	/// Implementations not supporting collision detection always return
	/// <c>false</c>.
	/// </remarks>
	public abstract bool HasCollision();
}
