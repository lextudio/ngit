/*
 * Copyright (C) 2018, Konrad Windszus <konrad_w@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Http;

using Sharpen;
using Constants = NGit.Constants;
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using FileSnapshot = NGit.Internal.Storage.File.FileSnapshot;
using FileUtils = NGit.Util.FileUtils;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using LockFile = NGit.Internal.Storage.File.LockFile;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>
/// Wraps all cookies persisted in a Netscape Cookie File Format
/// being referenced via the git config <see href="https://git-scm.com/docs/git-config#git-config-httpcookieFile">http.cookieFile</see>.
/// </summary>
/// <seealso href="https://curl.se/docs/http-cookies.html"/>
/// <seealso href="http://www.cookiecentral.com/faq/#3.5"/>
/// <seealso href="https://unix.stackexchange.com/questions/36531/format-of-cookies-when-using-wget"/>
/// <seealso href="https://github.com/curl/curl/blob/07ebaf837843124ee670e5b8c218b80b92e06e47/lib/cookie.c#L745"/>
/// <seealso href="https://github.com/curl/curl/blob/07ebaf837843124ee670e5b8c218b80b92e06e47/lib/cookie.c#L1417"/>
/// <seealso cref="NetscapeCookieFileCache"/>
/// <remarks>
/// <para>
/// It will only load the cookies lazily, i.e. before calling
/// <see cref="NetscapeCookieFile.GetCookies"/> the file is not evaluated. This class also
/// allows persisting cookies in that file format.
/// </para><para>
/// In general this class is not thread-safe. So any consumer needs to take care
/// of synchronization!</para>
/// </remarks>
public sealed class NetscapeCookieFile {
	[Sharpen.JavaName("HTTP_ONLY_PREAMBLE")] private const string HttpOnlyPreamble = "#HttpOnly_";

	//$NON-NLS-1$
	[Sharpen.JavaName("COLUMN_SEPARATOR")] private const string ColumnSeparator = "\t";

	//$NON-NLS-1$
	[Sharpen.JavaName("LINE_SEPARATOR")] private const string LineSeparator = "\n";

	//$NON-NLS-1$
	/// <summary>
	/// Maximum number of retries to acquire the lock for writing to the
	/// underlying file.
	/// </summary>
	[Sharpen.JavaName("LOCK_ACQUIRE_MAX_RETRY_COUNT")] private const int LockAcquireMaxRetryCount = 4;

	/// <summary>
	/// Sleep time in milliseconds between retries to acquire the lock for
	/// writing to the underlying file.
	/// </summary>
	[Sharpen.JavaName("LOCK_ACQUIRE_RETRY_SLEEP")] private const int LockAcquireRetrySleep = 500;

	private readonly global::Sharpen.Path path;

	private FileSnapshot snapshot;

	private byte[] hash;

	private readonly Instant createdAt;

	private Set<HttpCookie> cookies = null;

	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(NetscapeCookieFile));

	/// <param name="path">where to find the cookie file</param>
	public NetscapeCookieFile(global::Sharpen.Path path) : this(path, Instant.Now()) {
	}

	internal NetscapeCookieFile(global::Sharpen.Path path, Instant createdAt) {
		this.path = path;
		this.snapshot = FileSnapshot.Dirty;
		this.createdAt = createdAt;
	}

	/// <summary>Path to the underlying cookie file.</summary>
	/// <value>the path</value>
	public global::Sharpen.Path Path => path;

	/// <summary>Return all cookies from the underlying cookie file.</summary>
	/// <param name="refresh">
	/// if <c>true</c> updates the list from the underlying cookie
	///            file if it has been modified since the last read otherwise
	///            returns the current transient state. In case the cookie file
	///            has never been read before will always read from the
	///            underlying file disregarding the value of this parameter.
	/// </param>
	/// <returns>
	/// all cookies (may contain session cookies as well). This does not
	///         return a copy of the list but rather the original one. Every
	///         addition to the returned list can afterwards be persisted via
	///         <see cref="NetscapeCookieFile.Write"/>. Errors in the underlying file will not lead
	///         to exceptions but rather to an empty set being returned and the
	///         underlying error being logged.
	/// </returns>
	public Set<HttpCookie> GetCookies(bool refresh) {
		if (cookies == null || refresh) {
			try {
				byte[] @in = FileContentIfModified;
				Set<HttpCookie> newCookies = ParseCookieFile(@in, createdAt);
				if (cookies != null) {
					cookies = MergeCookies(newCookies, cookies);
				}
				else {
					cookies = newCookies;
				}
				return cookies;
			}
			catch (System.IO.IOException e) {
				Log.Warn(MessageFormat.Format(JGitText.Get().couldNotReadCookieFile, path), e);
				if (cookies == null) {
					cookies = new LinkedHashSet<HttpCookie>();
				}
			}
			catch (System.ArgumentException e) {
				Log.Warn(MessageFormat.Format(JGitText.Get().couldNotReadCookieFile, path), e);
				if (cookies == null) {
					cookies = new LinkedHashSet<HttpCookie>();
				}
			}
		}
		return cookies;
	}

	/// <summary>Parses the given file and extracts all cookie information from it.</summary>
	/// <param name="input">the file content to parse</param>
	/// <param name="createdAt">
	/// cookie creation time; used to calculate the maxAge based on
	///            the expiration date given within the file
	/// </param>
	/// <returns>
	/// the set of parsed cookies from the given file (even expired
	///         ones). If there is more than one cookie with the same name in
	///         this file the last one overwrites the first one!
	/// </returns>
	/// <exception cref="System.IO.IOException">if the given file could not be read for some reason</exception>
	/// <exception cref="System.ArgumentException">if the given file does not have a proper format</exception>
	private static Set<HttpCookie> ParseCookieFile(byte[] input, Instant createdAt) {
		string decoded = RawParseUtils.Decode(StandardCharsets.US_ASCII, input);
		Set<HttpCookie> cookies = new LinkedHashSet<HttpCookie>();
		using (BufferedReader reader = new BufferedReader(new StringReader(decoded)))
		{
			string line;
			while ((line = reader.ReadLine()) != null) {
				HttpCookie cookie = ParseLine(line, createdAt);
				if (cookie != null) {
					cookies.Add(cookie);
				}
			}
		}
		return cookies;
	}

	private static HttpCookie ParseLine(string line, Instant createdAt) {
		if (line.IsEmpty() || (line.StartsWithOrdinal("#") && !line.StartsWithOrdinal(HttpOnlyPreamble))) {
			return null;
		}
		string[] cookieLineParts = line.SplitRegex(ColumnSeparator, 7);
		if (cookieLineParts == null || cookieLineParts.Length <= 1) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().couldNotFindTabInLine, line));
		}
		if (cookieLineParts.Length < 7) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().couldNotFindSixTabsInLine, Integer.ValueOf(cookieLineParts.Length), line));
		}
		string name = cookieLineParts[5];
		string value = cookieLineParts[6];
		HttpCookie cookie = new HttpCookie(name, value);
		string domain = cookieLineParts[0];
		if (domain.StartsWithOrdinal(HttpOnlyPreamble)) {
			cookie.SetHttpOnly(true);
			domain = domain.Substring(HttpOnlyPreamble.Length);
		}
		// strip off leading "."
		// (https://tools.ietf.org/html/rfc6265#section-5.2.3)
		if (domain.StartsWithOrdinal(".")) {
			//$NON-NLS-1$
			domain = domain.Substring(1);
		}
		cookie.SetDomain(domain);
		// domain evaluation as boolean flag not considered (i.e. always assumed
		// to be true)
		cookie.SetPath(cookieLineParts[2]);
		cookie.SetSecure(Boolean.ParseBoolean(cookieLineParts[3]));
		long expires = Long.ParseLong(cookieLineParts[4]);
		// Older versions stored milliseconds. This heuristic to detect that
		// will cause trouble in the year 33658. :-)
		if (cookieLineParts[4].Length == 13) {
			expires = TimeUnit.MILLISECONDS.ToSeconds(expires);
		}
		long maxAge = expires - createdAt.GetEpochSecond();
		if (maxAge <= 0) {
			return null;
			// skip expired cookies
		}
		cookie.SetMaxAge(maxAge);
		return cookie;
	}

	/// <summary>
	/// Read the underlying file and return its content but only in case it has
	/// been modified since the last access.
	/// </summary>
	/// <value>
	/// the file contents in case the file has been modified since the
	///         last access, otherwise <c>null</c>
	/// </value>
	/// <exception cref="System.IO.IOException">if the file is not found or cannot be read</exception>
	/// <remarks>
	/// Internally calculates the hash and maintains <see cref="FileSnapshot"/>s to
	/// prevent issues described as <see href="https://github.com/git/git/blob/master/Documentation/technical/racy-git.txt">"Racy
	/// Git problem"</see>. Inspired by <see cref="FileBasedConfig.Load"/>.
	/// </remarks>
	private byte[] FileContentIfModified {
		get {
			int maxStaleRetries = 5;
			int retries = 0;
			File file = Path.ToFile();
			if (!file.Exists()) {
				Log.Warn(MessageFormat.Format(JGitText.Get().missingCookieFile, file.GetAbsolutePath()));
				return new byte[0];
			}
			while (true) {
				FileSnapshot oldSnapshot = snapshot;
				FileSnapshot newSnapshot = FileSnapshot.Save(file);
				try {
					byte[] @in = IO.ReadFully(file);
					byte[] newHash = Hash(@in);
					if (Arrays.Equals(hash, newHash)) {
						if (oldSnapshot.Equals(newSnapshot)) {
							oldSnapshot.SetClean(newSnapshot);
						}
						else {
							snapshot = newSnapshot;
						}
					}
					else {
						snapshot = newSnapshot;
						hash = newHash;
					}
					return @in;
				}
				catch (System.IO.FileNotFoundException e) {
					throw e;
				}
				catch (System.IO.IOException e) {
					if (FileUtils.IsStaleFileHandle(e) && retries < maxStaleRetries) {
						if (Log.IsDebugEnabled()) {
							Log.Debug(MessageFormat.Format(JGitText.Get().configHandleIsStale, Integer.ValueOf(retries)), e);
						}
						retries++;
						continue;
					}
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotReadFile, Path), e);
				}
			}
		}
	}

	private static byte[] Hash(byte[] @in) {
		return Constants.NewMessageDigest().Digest(@in);
	}

	/// <summary>
	/// Writes all the cookies being maintained in the set being returned by
	/// <see cref="NetscapeCookieFile.GetCookies"/> to the underlying file.
	/// </summary>
	/// <param name="url">
	/// url for which to write the cookies (important to derive
	///            default values for non-explicitly set attributes)
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// if the underlying cookie file could not be read or written or
	///             a problem with the lock file
	/// </exception>
	/// <exception cref="System.Threading.ThreadInterruptedException">if the thread is interrupted while waiting for the lock</exception>
	/// <remarks>Session-cookies will not be persisted.</remarks>
	public void Write(URL url) {
		try {
			byte[] cookieFileContent = FileContentIfModified;
			if (cookieFileContent != null) {
				Log.Debug("Reading the underlying cookie file '{}' " + "as it has been modified since " + "the last access", path);
				// reread new changes if necessary
				Set<HttpCookie> cookiesFromFile = ParseCookieFile(cookieFileContent, createdAt);
				this.cookies = MergeCookies(cookiesFromFile, cookies);
			}
		}
		catch (System.IO.FileNotFoundException e) {
			// ignore if file previously did not exist yet!
		}
		ByteArrayOutputStream output = new ByteArrayOutputStream();
		using (Writer writer = new OutputStreamWriter(output, StandardCharsets.US_ASCII))
		{
			Write(writer, cookies, url, createdAt);
		}
		LockFile lockFile = new LockFile(path.ToFile());
		for (int retryCount = 0; retryCount < LockAcquireMaxRetryCount; retryCount++) {
			if (lockFile.Lock()) {
				try {
					lockFile.SetNeedSnapshot(true);
					lockFile.Write(output.ToByteArray());
					if (!lockFile.Commit()) {
						throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotCommitWriteTo, path));
					}
				}
				finally {
					lockFile.Unlock();
				}
				return;
			}
			Thread.Sleep(LockAcquireRetrySleep);
		}
		throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotLock, lockFile));
	}

	/// <summary>
	/// Writes the given cookies to the file in the Netscape Cookie File Format
	/// (also used by curl).
	/// </summary>
	/// <param name="writer">the writer to use to persist the cookies</param>
	/// <param name="cookies">the cookies to write into the file</param>
	/// <param name="url">
	/// the url for which to write the cookie (to derive the default
	///            values for certain cookie attributes)
	/// </param>
	/// <param name="createdAt">
	/// cookie creation time; used to calculate a cookie's expiration
	///            time
	/// </param>
	/// <exception cref="System.IO.IOException">if an I/O error occurs</exception>
	internal static void Write(Writer writer, Collection<HttpCookie> cookies, URL url, Instant createdAt) {
		foreach (HttpCookie cookie in cookies) {
			WriteCookie(writer, cookie, url, createdAt);
		}
	}

	private static void WriteCookie(Writer writer, HttpCookie cookie, URL url, Instant createdAt) {
		if (cookie.GetMaxAge() <= 0) {
			return;
			// skip expired cookies
		}
		string domain = "";
		//$NON-NLS-1$
		if (cookie.IsHttpOnly()) {
			domain = HttpOnlyPreamble;
		}
		if (cookie.GetDomain() != null) {
			domain += cookie.GetDomain();
		}
		else {
			domain += url.GetHost();
		}
		writer.Write(domain);
		writer.Write(ColumnSeparator);
		writer.Write("TRUE");
		//$NON-NLS-1$
		writer.Write(ColumnSeparator);
		string path = cookie.GetPath();
		if (path == null) {
			path = url.GetPath();
		}
		writer.Write(path);
		writer.Write(ColumnSeparator);
		writer.Write(Boolean.ToString(cookie.GetSecure()).ToUpperCase());
		writer.Write(ColumnSeparator);
		string expirationDate;
		// whenCreated field is not accessible in HttpCookie
		expirationDate = Strings.ValueOf(createdAt.GetEpochSecond() + cookie.GetMaxAge());
		writer.Write(expirationDate);
		writer.Write(ColumnSeparator);
		writer.Write(cookie.GetName());
		writer.Write(ColumnSeparator);
		writer.Write(cookie.GetValue());
		writer.Write(LineSeparator);
	}

	/// <summary>
	/// Merge the given sets in the following way. All cookies from
	/// <c>cookies1</c> and <c>cookies2</c> are contained in the resulting set
	/// which have unique names. If there is a duplicate entry for one name only
	/// the entry from set <c>cookies1</c> ends up in the resulting set.
	/// </summary>
	/// <param name="cookies1">first set of cookies</param>
	/// <param name="cookies2">second set of cookies</param>
	/// <returns>the merged cookies</returns>
	internal static Set<HttpCookie> MergeCookies(Set<HttpCookie> cookies1, Set<HttpCookie> cookies2) {
		Set<HttpCookie> mergedCookies = new LinkedHashSet<HttpCookie>(cookies1);
		if (cookies2 != null) {
			mergedCookies.AddAll(cookies2);
		}
		return mergedCookies;
	}
}
