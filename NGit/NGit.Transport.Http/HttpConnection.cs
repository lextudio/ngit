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

/*
 * The interface of connections used during HTTP communication. This interface
 * is that subset of the interface exposed by {@link java.net.HttpURLConnection}
 * which is used by JGit
 *
 * @since 3.3
 */
public interface HttpConnection {
	/*
	 * HttpURLConnection#HTTP_OK
	 *
	 * @see HttpURLConnection#HTTP_OK
	 */
	public const int HTTP_OK = HttpURLConnection.HTTP_OK;

	/*
	 * HttpURLConnection#HTTP_CREATED
	 *
	 * @see HttpURLConnection#HTTP_CREATED
	 * @since 7.5
	 */
	public const int HTTP_CREATED = HttpURLConnection.HTTP_CREATED;

	/*
	 * HttpURLConnection#HTTP_NOT_AUTHORITATIVE
	 *
	 * @see HttpURLConnection#HTTP_NOT_AUTHORITATIVE
	 * @since 5.8
	 */
	public const int HTTP_NOT_AUTHORITATIVE = HttpURLConnection.HTTP_NOT_AUTHORITATIVE;

	/*
	 * HttpURLConnection#HTTP_MOVED_PERM
	 *
	 * @see HttpURLConnection#HTTP_MOVED_PERM
	 * @since 4.7
	 */
	public const int HTTP_MOVED_PERM = HttpURLConnection.HTTP_MOVED_PERM;

	/*
	 * HttpURLConnection#HTTP_MOVED_TEMP
	 *
	 * @see HttpURLConnection#HTTP_MOVED_TEMP
	 * @since 4.9
	 */
	public const int HTTP_MOVED_TEMP = HttpURLConnection.HTTP_MOVED_TEMP;

	/*
	 * HttpURLConnection#HTTP_SEE_OTHER
	 *
	 * @see HttpURLConnection#HTTP_SEE_OTHER
	 * @since 4.9
	 */
	public const int HTTP_SEE_OTHER = HttpURLConnection.HTTP_SEE_OTHER;

	/*
	 * HTTP 1.1 additional "temporary redirect" status code; value = 307.
	 *
	 * @see #HTTP_MOVED_TEMP
	 * @see <a href="https://tools.ietf.org/html/rfc7231#section-6.4.7">RFC
	 *      7231, section 6.4.7: 307 Temporary Redirect</a>
	 * @since 4.9
	 */
	public const int HTTP_11_MOVED_TEMP = 307;

	/*
	 * HTTP 1.1 additional "permanent redirect" status code; value = 308.
	 *
	 * @see #HTTP_MOVED_TEMP
	 * @see <a href="https://tools.ietf.org/html/rfc7538#section-3">RFC 7538,
	 *      section 3: 308 Permanent Redirect</a>
	 * @since 5.8
	 */
	public const int HTTP_11_MOVED_PERM = 308;

	/*
	 * HttpURLConnection#HTTP_NOT_FOUND
	 *
	 * @see HttpURLConnection#HTTP_NOT_FOUND
	 */
	public const int HTTP_NOT_FOUND = HttpURLConnection.HTTP_NOT_FOUND;

	/*
	 * HttpURLConnection#HTTP_UNAUTHORIZED
	 *
	 * @see HttpURLConnection#HTTP_UNAUTHORIZED
	 */
	public const int HTTP_UNAUTHORIZED = HttpURLConnection.HTTP_UNAUTHORIZED;

	/*
	 * HttpURLConnection#HTTP_FORBIDDEN
	 *
	 * @see HttpURLConnection#HTTP_FORBIDDEN
	 */
	public const int HTTP_FORBIDDEN = HttpURLConnection.HTTP_FORBIDDEN;

	/*
	 * Get response code
	 *
	 * @see HttpURLConnection#getResponseCode()
	 * @return the HTTP Status-Code, or -1
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	int ResponseCode { get; }

	/*
	 * Get URL
	 *
	 * @see HttpURLConnection#getURL()
	 * @return the URL.
	 */
	global::Sharpen.URL URL { get; }

	/*
	 * Get response message
	 *
	 * @see HttpURLConnection#getResponseMessage()
	 * @return the HTTP response message, or <code>null</code>
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	string ResponseMessage { get; }

	/*
	 * Get map of header fields
	 *
	 * @see HttpURLConnection#getHeaderFields()
	 * @return a Map of header fields
	 */
	Map<string, List<string>> HeaderFields { get; }

	/*
	 * Set request property
	 *
	 * @see HttpURLConnection#setRequestProperty(String, String)
	 * @param key
	 *            the keyword by which the request is known (e.g., "
	 *            <code>Accept</code>").
	 * @param value
	 *            the value associated with it.
	 */
	void SetRequestProperty(string key, string value);

	/*
	 * Get request method
	 *
	 * @see HttpURLConnection#getRequestMethod()
	 * @return the HTTP request method
	 */
	string RequestMethod {
		get;
		/*
		 * Set request method
		 *
		 * @see HttpURLConnection#setRequestMethod(String)
		 * @param method
		 *            the HTTP method
		 * @exception ProtocolException
		 *                if the method cannot be reset or if the requested method
		 *                isn't valid for HTTP.
		 * @throws java.net.ProtocolException
		 *             if any.
		 */
		set;
	}

	/*
	 * Set if to use caches
	 *
	 * @see HttpURLConnection#setUseCaches(boolean)
	 * @param usecaches
	 *            a <code>boolean</code> indicating whether or not to allow
	 *            caching
	 */
	void SetUseCaches(bool usecaches);

	/*
	 * Set connect timeout
	 *
	 * @see HttpURLConnection#setConnectTimeout(int)
	 * @param timeout
	 *            an <code>int</code> that specifies the connect timeout value
	 *            in milliseconds
	 */
	void SetConnectTimeout(int timeout);

	/*
	 * Set read timeout
	 *
	 * @see HttpURLConnection#setReadTimeout(int)
	 * @param timeout
	 *            an <code>int</code> that specifies the timeout value to be
	 *            used in milliseconds
	 */
	void SetReadTimeout(int timeout);

	/*
	 * Get content type
	 *
	 * @see HttpURLConnection#getContentType()
	 * @return the content type of the resource that the URL references, or
	 *         <code>null</code> if not known.
	 */
	string ContentType { get; }

	/*
	 * Get input stream
	 *
	 * @see HttpURLConnection#getInputStream()
	 * @return an input stream that reads from this open connection.
	 * @exception IOException
	 *                if an I/O error occurs while creating the input stream.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	global::Sharpen.InputStream InputStream { get; }

	/*
	 * Get header field. According to
	 * <a href="https://tools.ietf.org/html/rfc2616#section-4.2">RFC 2616</a>
	 * header field names are case insensitive. Header fields defined
	 * as a comma separated list can have multiple header fields with the same
	 * field name. This method only returns one of these header fields. If you
	 * want the union of all values of all multiple header fields with the same
	 * field name then use {@link #getHeaderFields(String)}
	 *
	 * @see HttpURLConnection#getHeaderField(String)
	 * @param name
	 *            the name of a header field.
	 * @return the value of the named header field, or <code>null</code> if
	 *         there is no such field in the header.
	 */
	string GetHeaderField(string name);

	/*
	 * Get all values of given header field. According to
	 * <a href="https://tools.ietf.org/html/rfc2616#section-4.2">RFC 2616</a>
	 * header field names are case insensitive. Header fields defined
	 * as a comma separated list can have multiple header fields with the same
	 * field name. This method does not validate if the given header field is
	 * defined as a comma separated list.
	 *
	 * @param name
	 *            the name of a header field.
	 * @return the list of values of the named header field
	 * @since 5.2
	 */
	List<string> GetHeaderFields(string name);

	/*
	 * Get content length
	 *
	 * @see HttpURLConnection#getContentLength()
	 * @return the content length of the resource that this connection's URL
	 *         references, {@code -1} if the content length is not known, or if
	 *         the content length is greater than Integer.MAX_VALUE.
	 */
	int ContentLength { get; }

	/*
	 * Set whether or not to follow HTTP redirects.
	 *
	 * @see HttpURLConnection#setInstanceFollowRedirects(boolean)
	 * @param followRedirects
	 *            a <code>boolean</code> indicating whether or not to follow
	 *            HTTP redirects.
	 */
	void SetInstanceFollowRedirects(bool followRedirects);

	/*
	 * Set if to do output
	 *
	 * @see HttpURLConnection#setDoOutput(boolean)
	 * @param dooutput
	 *            the new value.
	 */
	void SetDoOutput(bool dooutput);

	/*
	 * Set fixed length streaming mode
	 *
	 * @see HttpURLConnection#setFixedLengthStreamingMode(int)
	 * @param contentLength
	 *            The number of bytes which will be written to the OutputStream.
	 */
	void SetFixedLengthStreamingMode(int contentLength);

	/*
	 * Get output stream
	 *
	 * @see HttpURLConnection#getOutputStream()
	 * @return an output stream that writes to this connection.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	global::Sharpen.OutputStream OutputStream { get; }

	/*
	 * Set chunked streaming mode
	 *
	 * @see HttpURLConnection#setChunkedStreamingMode(int)
	 * @param chunklen
	 *            The number of bytes to write in each chunk. If chunklen is
	 *            less than or equal to zero, a default value will be used.
	 */
	void SetChunkedStreamingMode(int chunklen);

	/*
	 * Whether we use a proxy
	 *
	 * @see HttpURLConnection#usingProxy()
	 * @return a boolean indicating if the connection is using a proxy.
	 */
	bool UsingProxy();

	/*
	 * Connect
	 *
	 * @see HttpURLConnection#connect()
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	void Connect();

	/*
	 * Configure the connection so that it can be used for https communication.
	 *
	 * @param km
	 *            the keymanager managing the key material used to authenticate
	 *            the local SSLSocket to its peer
	 * @param tm
	 *            the trustmanager responsible for managing the trust material
	 *            that is used when making trust decisions, and for deciding
	 *            whether credentials presented by a peer should be accepted.
	 * @param random
	 *            the source of randomness for this generator or null. See
	 *            {@link javax.net.ssl.SSLContext#init(KeyManager[], TrustManager[], SecureRandom)}
	 * @throws java.security.NoSuchAlgorithmException
	 *             if algorithm isn't available
	 * @throws java.security.KeyManagementException
	 *             if key management failed
	 */
	void Configure(KeyManager[] km, TrustManager[] tm, SecureRandom random);

	/*
	 * Set the {@link javax.net.ssl.HostnameVerifier} used during https
	 * communication
	 *
	 * @param hostnameverifier
	 *            a {@link javax.net.ssl.HostnameVerifier} object.
	 * @throws java.security.NoSuchAlgorithmException
	 *             if algorithm isn't available
	 * @throws java.security.KeyManagementException
	 *             if key management failed
	 */
	void SetHostnameVerifier(HostnameVerifier hostnameverifier);
}
