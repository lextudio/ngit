/*
 * Copyright (C) 2013, 2017 Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Http;

using Sharpen;

/// <summary>
/// The interface of connections used during HTTP communication. This interface
/// is that subset of the interface exposed by <c>java.net.HttpURLConnection</c>
/// which is used by JGit
/// </summary>
[Sharpen.JavaName("HttpConnection")]
public interface IHttpConnection {
	/// <summary>HttpURLConnection#HTTP_OK</summary>
	[Sharpen.JavaName("HTTP_OK")] public const int HttpOk = HttpURLConnection.HTTP_OK;

	/// <summary>HttpURLConnection#HTTP_CREATED</summary>
	[Sharpen.JavaName("HTTP_CREATED")] public const int HttpCreated = HttpURLConnection.HTTP_CREATED;

	/// <summary>HttpURLConnection#HTTP_NOT_AUTHORITATIVE</summary>
	[Sharpen.JavaName("HTTP_NOT_AUTHORITATIVE")] public const int HttpNotAuthoritative = HttpURLConnection.HTTP_NOT_AUTHORITATIVE;

	/// <summary>HttpURLConnection#HTTP_MOVED_PERM</summary>
	[Sharpen.JavaName("HTTP_MOVED_PERM")] public const int HttpMovedPerm = HttpURLConnection.HTTP_MOVED_PERM;

	/// <summary>HttpURLConnection#HTTP_MOVED_TEMP</summary>
	[Sharpen.JavaName("HTTP_MOVED_TEMP")] public const int HttpMovedTemp = HttpURLConnection.HTTP_MOVED_TEMP;

	/// <summary>HttpURLConnection#HTTP_SEE_OTHER</summary>
	[Sharpen.JavaName("HTTP_SEE_OTHER")] public const int HttpSeeOther = HttpURLConnection.HTTP_SEE_OTHER;

	/// <summary>HTTP 1.1 additional "temporary redirect" status code; value = 307.</summary>
	/// <seealso cref="IHttpConnection.HttpMovedTemp"/>
	/// <seealso href="https://tools.ietf.org/html/rfc7231#section-6.4.7"/>
	[Sharpen.JavaName("HTTP_11_MOVED_TEMP")] public const int Http11MovedTemp = 307;

	/// <summary>HTTP 1.1 additional "permanent redirect" status code; value = 308.</summary>
	/// <seealso cref="IHttpConnection.HttpMovedTemp"/>
	/// <seealso href="https://tools.ietf.org/html/rfc7538#section-3"/>
	[Sharpen.JavaName("HTTP_11_MOVED_PERM")] public const int Http11MovedPerm = 308;

	/// <summary>HttpURLConnection#HTTP_NOT_FOUND</summary>
	[Sharpen.JavaName("HTTP_NOT_FOUND")] public const int HttpNotFound = HttpURLConnection.HTTP_NOT_FOUND;

	/// <summary>HttpURLConnection#HTTP_UNAUTHORIZED</summary>
	[Sharpen.JavaName("HTTP_UNAUTHORIZED")] public const int HttpUnauthorized = HttpURLConnection.HTTP_UNAUTHORIZED;

	/// <summary>HttpURLConnection#HTTP_FORBIDDEN</summary>
	[Sharpen.JavaName("HTTP_FORBIDDEN")] public const int HttpForbidden = HttpURLConnection.HTTP_FORBIDDEN;

	/// <summary>Get response code</summary>
	/// <value>the HTTP Status-Code, or -1</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	int ResponseCode { get; }

	/// <summary>Get URL</summary>
	/// <value>the URL.</value>
	global::Sharpen.URL URL { get; }

	/// <summary>Get response message</summary>
	/// <value>the HTTP response message, or <c>null</c></value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	string ResponseMessage { get; }

	/// <summary>Get map of header fields</summary>
	/// <value>a Map of header fields</value>
	Map<string, List<string>> HeaderFields { get; }

	/// <summary>Set request property</summary>
	/// <param name="key">
	/// the keyword by which the request is known (e.g., "
	///            <c>Accept</c>").
	/// </param>
	/// <param name="value">the value associated with it.</param>
	void SetRequestProperty(string key, string value);

	/// <summary>Get request method</summary>
	/// <value>the HTTP request method</value>
	string RequestMethod { get; set; }

	/// <summary>Set if to use caches</summary>
	/// <param name="usecaches">
	/// a <c>boolean</c> indicating whether or not to allow
	///            caching
	/// </param>
	void SetUseCaches(bool usecaches);

	/// <summary>Set connect timeout</summary>
	/// <param name="timeout">
	/// an <c>int</c> that specifies the connect timeout value
	///            in milliseconds
	/// </param>
	void SetConnectTimeout(int timeout);

	/// <summary>Set read timeout</summary>
	/// <param name="timeout">
	/// an <c>int</c> that specifies the timeout value to be
	///            used in milliseconds
	/// </param>
	void SetReadTimeout(int timeout);

	/// <summary>Get content type</summary>
	/// <value>
	/// the content type of the resource that the URL references, or
	///         <c>null</c> if not known.
	/// </value>
	string ContentType { get; }

	/// <summary>Get input stream</summary>
	/// <value>an input stream that reads from this open connection.</value>
	/// <exception cref="System.IO.IOException">if an I/O error occurs while creating the input stream.</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	global::Sharpen.InputStream InputStream { get; }

	/// <summary>
	/// Get header field. According to
	/// <see href="https://tools.ietf.org/html/rfc2616#section-4.2">RFC 2616</see>
	/// header field names are case insensitive. Header fields defined
	/// as a comma separated list can have multiple header fields with the same
	/// field name. This method only returns one of these header fields. If you
	/// want the union of all values of all multiple header fields with the same
	/// field name then use <see cref="IHttpConnection.GetHeaderFields"/>
	/// </summary>
	/// <param name="name">the name of a header field.</param>
	/// <returns>
	/// the value of the named header field, or <c>null</c> if
	///         there is no such field in the header.
	/// </returns>
	string GetHeaderField(string name);

	/// <summary>
	/// Get all values of given header field. According to
	/// <see href="https://tools.ietf.org/html/rfc2616#section-4.2">RFC 2616</see>
	/// header field names are case insensitive. Header fields defined
	/// as a comma separated list can have multiple header fields with the same
	/// field name. This method does not validate if the given header field is
	/// defined as a comma separated list.
	/// </summary>
	/// <param name="name">the name of a header field.</param>
	/// <returns>the list of values of the named header field</returns>
	List<string> GetHeaderFields(string name);

	/// <summary>Get content length</summary>
	/// <value>
	/// the content length of the resource that this connection's URL
	///         references, <c>-1</c> if the content length is not known, or if
	///         the content length is greater than Integer.MAX_VALUE.
	/// </value>
	int ContentLength { get; }

	/// <summary>Set whether or not to follow HTTP redirects.</summary>
	/// <param name="followRedirects">
	/// a <c>boolean</c> indicating whether or not to follow
	///            HTTP redirects.
	/// </param>
	void SetInstanceFollowRedirects(bool followRedirects);

	/// <summary>Set if to do output</summary>
	/// <param name="dooutput">the new value.</param>
	void SetDoOutput(bool dooutput);

	/// <summary>Set fixed length streaming mode</summary>
	/// <param name="contentLength">The number of bytes which will be written to the OutputStream.</param>
	void SetFixedLengthStreamingMode(int contentLength);

	/// <summary>Get output stream</summary>
	/// <value>an output stream that writes to this connection.</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	global::Sharpen.OutputStream OutputStream { get; }

	/// <summary>Set chunked streaming mode</summary>
	/// <param name="chunklen">
	/// The number of bytes to write in each chunk. If chunklen is
	///            less than or equal to zero, a default value will be used.
	/// </param>
	void SetChunkedStreamingMode(int chunklen);

	/// <summary>Whether we use a proxy</summary>
	/// <returns>a boolean indicating if the connection is using a proxy.</returns>
	bool UsingProxy();

	/// <summary>Connect</summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	void Connect();

	/// <summary>Configure the connection so that it can be used for https communication.</summary>
	/// <param name="km">
	/// the keymanager managing the key material used to authenticate
	///            the local SSLSocket to its peer
	/// </param>
	/// <param name="tm">
	/// the trustmanager responsible for managing the trust material
	///            that is used when making trust decisions, and for deciding
	///            whether credentials presented by a peer should be accepted.
	/// </param>
	/// <param name="random">
	/// the source of randomness for this generator or null. See
	///            <c>javax.net.ssl.SSLContext.init(KeyManager[], TrustManager[], SecureRandom)</c>
	/// </param>
	/// <remarks>
	/// <para>Throws <c>java.security.NoSuchAlgorithmException</c> if algorithm isn't available</para><para>Throws <c>java.security.KeyManagementException</c> if key management failed</para>
	/// </remarks>
	void Configure(KeyManager[] km, TrustManager[] tm, SecureRandom random);

	/// <summary>
	/// Set the <c>javax.net.ssl.HostnameVerifier</c> used during https
	/// communication
	/// </summary>
	/// <param name="hostnameverifier">a <c>javax.net.ssl.HostnameVerifier</c> object.</param>
	/// <remarks>
	/// <para>Throws <c>java.security.NoSuchAlgorithmException</c> if algorithm isn't available</para><para>Throws <c>java.security.KeyManagementException</c> if key management failed</para>
	/// </remarks>
	void SetHostnameVerifier(HostnameVerifier hostnameverifier);
}
