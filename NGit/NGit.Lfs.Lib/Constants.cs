/*
 * Copyright (C) 2015, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Lib;

using Sharpen;
using LfsText = NGit.Lfs.Internal.LfsText;

/// <summary>Misc. constants used throughout JGit LFS extension.</summary>
public sealed class Constants {
	/// <summary>lfs folder/section/filter name</summary>
	public const string LFS = "lfs";

	/// <summary>Hash function used natively by Git LFS extension for large objects.</summary>
	public const string LONG_HASH_FUNCTION = "SHA-256";

	/// <summary>A Git LFS large object hash is 256 bits, i.e. 32 bytes.</summary>
	/// <remarks>
	/// Changing this assumption is not going to be as easy as changing this
	/// declaration.
	/// </remarks>
	public const int LONG_OBJECT_ID_LENGTH = 32;

	/// <summary>
	/// A Git LFS large object can be expressed as a 64 character string of
	/// hexadecimal digits.
	/// </summary>
	/// <seealso cref="Constants.LONG_OBJECT_ID_LENGTH"/>
	public const int LONG_OBJECT_ID_STRING_LENGTH = LONG_OBJECT_ID_LENGTH * 2;

	/// <summary>LFS upload operation.</summary>
	public const string UPLOAD = "upload";

	/// <summary>LFS download operation.</summary>
	public const string DOWNLOAD = "download";

	/// <summary>LFS verify operation.</summary>
	public const string VERIFY = "verify";

	/// <summary>Prefix for all LFS related filters.</summary>
	public const string ATTR_FILTER_DRIVER_PREFIX = "lfs/";

	/// <summary>Config file name for lfs specific configuration</summary>
	public const string DOT_LFS_CONFIG = ".lfsconfig";

	/// <summary>Create a new digest function for objects.</summary>
	/// <returns>a new digest object.</returns>
	/// <exception cref="System.Exception">
	/// this Java virtual machine does not support the required hash
	///             function. Very unlikely given that JGit uses a hash function
	///             that is in the Java reference specification.
	/// </exception>
	public static MessageDigest NewMessageDigest() {
		try {
			return MessageDigest.GetInstance(LONG_HASH_FUNCTION);
		}
		catch (NoSuchAlgorithmException nsae) {
			throw new Sharpen.RuntimeException(MessageFormat.Format(LfsText.Get().requiredHashFunctionNotAvailable, LONG_HASH_FUNCTION), nsae);
		}
	}

	/// <summary>
	/// Content type used by LFS REST API as defined in <see href="https://github.com/github/git-lfs/blob/master/docs/api/v1/http-v1-batch.md">
	/// https://github.com/github/git-lfs/blob/master/docs/api/v1/http-v1-batch.md</see>
	/// </summary>
	public const string CONTENT_TYPE_GIT_LFS_JSON = "application/vnd.git-lfs+json";

	/// <summary>
	/// "Arbitrary binary data" as defined in
	/// <see href="https://www.ietf.org/rfc/rfc2046.txt">RFC 2046</see>
	/// </summary>
	public const string HDR_APPLICATION_OCTET_STREAM = "application/octet-stream";

	static Constants() {
		{
			if (LONG_OBJECT_ID_LENGTH != NewMessageDigest().GetDigestLength()) {
				throw new LinkageError(LfsText.Get().incorrectLONG_OBJECT_ID_LENGTH);
			}
		}
	}
}
