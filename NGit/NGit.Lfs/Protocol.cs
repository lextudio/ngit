/*
 * Copyright (C) 2016, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2015, Sasa Zivkov <sasa.zivkov@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs;

using Sharpen;

/// <summary>
/// This interface describes the network protocol used between lfs client and lfs
/// server
/// </summary>
[Sharpen.JavaName("Protocol")]
public interface IProtocol {
	/// <summary>A request sent to an LFS server</summary>
	public class Request {
		/// <summary>The operation of this request</summary>
		public string operation;

		/// <summary>The objects of this request</summary>
		public List<IProtocol.ObjectSpec> objects;
	}

	/// <summary>A response received from an LFS server</summary>
	public class Response {
		public List<IProtocol.ObjectInfo> objects;
	}

	/// <summary>
	/// MetaData of an LFS object. Needs to be specified when requesting objects
	/// from the LFS server and is also returned in the response
	/// </summary>
	public class ObjectSpec {
		public string oid;

		// the objectid
		public long size;
	}

	/// <summary>
	/// Describes in a response all actions the LFS server offers for a single
	/// object
	/// </summary>
	public class ObjectInfo : IProtocol.ObjectSpec {
		public Map<string, IProtocol.Action> actions;

		// Maps operation to action
		public IProtocol.Error error;
	}

	/// <summary>
	/// Describes in a Response a single action the client can execute on a
	/// single object
	/// </summary>
	public class Action {
		public string href;

		public Map<string, string> header;
	}

	/// <summary>An action with an additional expiration timestamp</summary>
	public class ExpiringAction : IProtocol.Action {
		/// <summary>Absolute date/time in format "yyyy-MM-dd'T'HH:mm:ss.SSSX"</summary>
		public string expiresAt;

		/// <summary>
		/// Validity time in milliseconds (preferred over expiresAt as specified:
		/// https://github.com/git-lfs/git-lfs/blob/master/docs/api/authentication.md)
		/// </summary>
		public string expiresIn;
	}

	/// <summary>Describes an error to be returned by the LFS batch API</summary>
	// TODO(ms): rename this class in next major release
	public class Error {
		public int code;

		public string message;
	}

	/// <summary>The "download" operation</summary>
	[Sharpen.JavaName("OPERATION_DOWNLOAD")] public const string OperationDownload = "download";

	//$NON-NLS-1$
	/// <summary>The "upload" operation</summary>
	[Sharpen.JavaName("OPERATION_UPLOAD")] public const string OperationUpload = "upload";

	//$NON-NLS-1$
	/// <summary>The contenttype used in LFS requests</summary>
	[Sharpen.JavaName("CONTENTTYPE_VND_GIT_LFS_JSON")] public const string ContenttypeVndGitLfsJson = "application/vnd.git-lfs+json; charset=utf-8";

	//$NON-NLS-1$
	/// <summary>Authorization header when auto-discovering via SSH.</summary>
	[Sharpen.JavaName("HDR_AUTH")] public const string HdrAuth = "Authorization";

	//$NON-NLS-1$
	/// <summary>Prefix of authentication token obtained through SSH.</summary>
	[Sharpen.JavaName("HDR_AUTH_SSH_PREFIX")] public const string HdrAuthSshPrefix = "Ssh: ";

	//$NON-NLS-1$
	/// <summary>Path to the LFS info servlet.</summary>
	[Sharpen.JavaName("INFO_LFS_ENDPOINT")] public const string InfoLfsEndpoint = "/info/lfs";

	//$NON-NLS-1$
	/// <summary>Path to the LFS objects servlet.</summary>
	[Sharpen.JavaName("OBJECTS_LFS_ENDPOINT")] public const string ObjectsLfsEndpoint = "/objects/batch";

	//$NON-NLS-1$
	/// <summary>Gson instance for handling this protocol</summary>
	/// <returns>
	/// a <c>Gson</c> instance suitable for handling this
	///         <see cref="IProtocol"/>
	/// </returns>
	public static global::Sharpen.Gson Gson() {
		return (new GsonBuilder()).SetFieldNamingPolicy(FieldNamingPolicy.LOWER_CASE_WITH_UNDERSCORES).DisableHtmlEscaping().Create();
	}
}
