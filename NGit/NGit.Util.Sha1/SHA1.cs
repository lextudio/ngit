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

/*
 * SHA-1 interface from FIPS 180-1 / RFC 3174 with optional collision detection.
 * Some implementations may not support collision detection.
 * <p>
 * See <a href="https://tools.ietf.org/html/rfc3174">RFC 3174</a>.
 */
public abstract class SHA1 {
	/*
	 * SHA1 implementations available in JGit
	 *
	 * @since 5.13.2
	 */
	public class Sha1Implementation : Sharpen.Enum {
		/*
		 * {@link SHA1Java} implemented in Java, supports collision detection.
		 */
		public static readonly Sha1Implementation JAVA = (Sha1Implementation)new Sha1Implementation(typeof(SHA1Java)).Init("JAVA", 0);

		/*
		 * Native implementation based on JDK's {@link MessageDigest}.
		 */
		public static readonly Sha1Implementation JDKNATIVE = (Sha1Implementation)new Sha1Implementation(typeof(SHA1Native)).Init("JDKNATIVE", 1);

		private static readonly Sha1Implementation[] values_ = { JAVA, JDKNATIVE };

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
			return SystemReader.GetInstance().GetUserConfig().GetEnum<SHA1.Sha1Implementation>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.SHA1_IMPLEMENTATION, SHA1.Sha1Implementation.JAVA);
		}
		catch (ConfigInvalidException e) {
			return SHA1.Sha1Implementation.JAVA;
		}
		catch (System.IO.IOException e) {
			return SHA1.Sha1Implementation.JAVA;
		}
	}

	private static SHA1.Sha1Implementation GetImplementation() {
		string fromSystemProperty = JavaSystem.GetProperty("org.eclipse.jgit.util.sha1.implementation");
		//$NON-NLS-1$
		if (fromSystemProperty == null) {
			return SHA1_IMPLEMENTATION;
		}
		if (fromSystemProperty.EqualsIgnoreCase(SHA1.Sha1Implementation.JAVA.Name())) {
			return SHA1.Sha1Implementation.JAVA;
		}
		if (fromSystemProperty.EqualsIgnoreCase(SHA1.Sha1Implementation.JDKNATIVE.Name())) {
			return SHA1.Sha1Implementation.JDKNATIVE;
		}
		return SHA1_IMPLEMENTATION;
	}

	/*
	 * Create a new context to compute a SHA-1 hash of data.
	 * <p>
	 * If {@code core.sha1Implementation = jdkNative} in the user level global
	 * git configuration or the system property
	 * {@code org.eclipse.jgit.util.sha1.implementation = jdkNative} it will
	 * create an object using the implementation in the JDK. If both are set the
	 * system property takes precedence. Otherwise the pure Java implementation
	 * will be used which supports collision detection but is slower.
	 *
	 * @return a new context to compute a SHA-1 hash of data.
	 */
	public static SHA1 NewInstance() {
		if (GetImplementation() == SHA1.Sha1Implementation.JDKNATIVE) {
			return new SHA1Native();
		}
		return new SHA1Java();
	}

	/*
	 * Update the digest computation by adding a byte.
	 *
	 * @param b a byte.
	 */
	public abstract void Update(byte b);

	/*
	 * Update the digest computation by adding bytes to the message.
	 *
	 * @param in
	 *            input array of bytes.
	 */
	public abstract void Update(byte[] @in);

	/*
	 * Update the digest computation by adding bytes to the message.
	 *
	 * @param in
	 *            input array of bytes.
	 * @param p
	 *            offset to start at from {@code in}.
	 * @param len
	 *            number of bytes to hash.
	 */
	public abstract void Update(byte[] @in, int p, int len);

	/*
	 * Finish the digest and return the resulting hash.
	 * <p>
	 * Once {@code digest()} is called, this instance should be discarded.
	 *
	 * @return the bytes for the resulting hash.
	 * @throws org.eclipse.jgit.util.sha1.Sha1CollisionException
	 *             if a collision was detected and safeHash is false.
	 */
	public abstract byte[] Digest();

	/*
	 * Finish the digest and return the resulting hash.
	 * <p>
	 * Once {@code digest()} is called, this instance should be discarded.
	 *
	 * @return the ObjectId for the resulting hash.
	 * @throws org.eclipse.jgit.util.sha1.Sha1CollisionException
	 *             if a collision was detected and safeHash is false.
	 */
	public abstract ObjectId ToObjectId();

	/*
	 * Finish the digest and return the resulting hash.
	 * <p>
	 * Once {@code digest()} is called, this instance should be discarded.
	 *
	 * @param id
	 *            destination to copy the digest to.
	 * @throws org.eclipse.jgit.util.sha1.Sha1CollisionException
	 *             if a collision was detected and safeHash is false.
	 */
	public abstract void Digest(MutableObjectId id);

	/*
	 * Reset this instance to compute another hash.
	 *
	 * @return {@code this}.
	 */
	public abstract SHA1 Reset();

	/*
	 * Enable likely collision detection.
	 * <p>
	 * Default for implementations supporting collision detection is
	 * {@code true}.
	 * <p>
	 * Implementations not supporting collision detection ignore calls to this
	 * method.
	 *
	 * @param detect
	 *            a boolean.
	 * @return {@code this}
	 */
	public abstract SHA1 SetDetectCollision(bool detect);

	/*
	 * Check if a collision was detected. This method only returns an accurate
	 * result after the digest was obtained through {@link #digest()},
	 * {@link #digest(MutableObjectId)} or {@link #toObjectId()}, as the hashing
	 * function must finish processing to know the final state.
	 * <p>
	 * Implementations not supporting collision detection always return
	 * {@code false}.
	 *
	 * @return {@code true} if a likely collision was detected.
	 */
	public abstract bool HasCollision();
}
