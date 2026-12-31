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
using FileSnapshot = NGit.Internal.Storage.File.FileSnapshot;
using FileUtils = NGit.Util.FileUtils;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using LockFile = NGit.Internal.Storage.File.LockFile;
using RawParseUtils = NGit.Util.RawParseUtils;

/*
 * Wraps all cookies persisted in a <strong>Netscape Cookie File Format</strong>
 * being referenced via the git config <a href=
 * "https://git-scm.com/docs/git-config#git-config-httpcookieFile">http.cookieFile</a>.
 * <p>
 * It will only load the cookies lazily, i.e. before calling
 * {@link #getCookies(boolean)} the file is not evaluated. This class also
 * allows persisting cookies in that file format.
 * <p>
 * In general this class is not thread-safe. So any consumer needs to take care
 * of synchronization!
 *
 * @see <a href="https://curl.se/docs/http-cookies.html">Cookie file format</a>
 * @see <a href="http://www.cookiecentral.com/faq/#3.5">Netscape Cookie File
 *      Format</a>
 * @see <a href=
 *      "https://unix.stackexchange.com/questions/36531/format-of-cookies-when-using-wget">Cookie
 *      format for wget</a>
 * @see <a href=
 *      "https://github.com/curl/curl/blob/07ebaf837843124ee670e5b8c218b80b92e06e47/lib/cookie.c#L745">libcurl
 *      Cookie file parsing</a>
 * @see <a href=
 *      "https://github.com/curl/curl/blob/07ebaf837843124ee670e5b8c218b80b92e06e47/lib/cookie.c#L1417">libcurl
 *      Cookie file writing</a>
 * @see NetscapeCookieFileCache
 */
public sealed class NetscapeCookieFile {
	private const string HTTP_ONLY_PREAMBLE = "#HttpOnly_";

	//$NON-NLS-1$
	private const string COLUMN_SEPARATOR = "\t";

	//$NON-NLS-1$
	private const string LINE_SEPARATOR = "\n";

	//$NON-NLS-1$
	/*
	 * Maximum number of retries to acquire the lock for writing to the
	 * underlying file.
	 */
	private const int LOCK_ACQUIRE_MAX_RETRY_COUNT = 4;

	/*
	 * Sleep time in milliseconds between retries to acquire the lock for
	 * writing to the underlying file.
	 */
	private const int LOCK_ACQUIRE_RETRY_SLEEP = 500;

	private readonly global::Sharpen.Path path;

	private FileSnapshot snapshot;

	private byte[] hash;

	private readonly Instant createdAt;

	private Set<HttpCookie> cookies = null;

	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(NetscapeCookieFile));

	/*
	 * @param path
	 *            where to find the cookie file
	 */
	public NetscapeCookieFile(global::Sharpen.Path path) : this(path, Instant.Now()) {
	}

	internal NetscapeCookieFile(global::Sharpen.Path path, Instant createdAt) {
		this.path = path;
		this.snapshot = FileSnapshot.DIRTY;
		this.createdAt = createdAt;
	}

	/*
	 * Path to the underlying cookie file.
	 *
	 * @return the path
	 */
	public global::Sharpen.Path Path => path;

	/*
	 * Return all cookies from the underlying cookie file.
	 *
	 * @param refresh
	 *            if {@code true} updates the list from the underlying cookie
	 *            file if it has been modified since the last read otherwise
	 *            returns the current transient state. In case the cookie file
	 *            has never been read before will always read from the
	 *            underlying file disregarding the value of this parameter.
	 * @return all cookies (may contain session cookies as well). This does not
	 *         return a copy of the list but rather the original one. Every
	 *         addition to the returned list can afterwards be persisted via
	 *         {@link #write(URL)}. Errors in the underlying file will not lead
	 *         to exceptions but rather to an empty set being returned and the
	 *         underlying error being logged.
	 */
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
				LOG.Warn(MessageFormat.Format(JGitText.Get().couldNotReadCookieFile, path), e);
				if (cookies == null) {
					cookies = new LinkedHashSet<HttpCookie>();
				}
			}
			catch (System.ArgumentException e) {
				LOG.Warn(MessageFormat.Format(JGitText.Get().couldNotReadCookieFile, path), e);
				if (cookies == null) {
					cookies = new LinkedHashSet<HttpCookie>();
				}
			}
		}
		return cookies;
	}

	/*
	 * Parses the given file and extracts all cookie information from it.
	 *
	 * @param input
	 *            the file content to parse
	 * @param createdAt
	 *            cookie creation time; used to calculate the maxAge based on
	 *            the expiration date given within the file
	 * @return the set of parsed cookies from the given file (even expired
	 *         ones). If there is more than one cookie with the same name in
	 *         this file the last one overwrites the first one!
	 * @throws IOException
	 *             if the given file could not be read for some reason
	 * @throws IllegalArgumentException
	 *             if the given file does not have a proper format
	 */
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
		if (line.IsEmpty() || (line.StartsWithOrdinal("#") && !line.StartsWithOrdinal(HTTP_ONLY_PREAMBLE))) {
			return null;
		}
		string[] cookieLineParts = line.SplitRegex(COLUMN_SEPARATOR, 7);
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
		if (domain.StartsWithOrdinal(HTTP_ONLY_PREAMBLE)) {
			cookie.SetHttpOnly(true);
			domain = domain.Substring(HTTP_ONLY_PREAMBLE.Length);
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

	/*
	 * Read the underlying file and return its content but only in case it has
	 * been modified since the last access.
	 * <p>
	 * Internally calculates the hash and maintains {@link FileSnapshot}s to
	 * prevent issues described as <a href=
	 * "https://github.com/git/git/blob/master/Documentation/technical/racy-git.txt">"Racy
	 * Git problem"</a>. Inspired by {@link FileBasedConfig#load()}.
	 *
	 * @return the file contents in case the file has been modified since the
	 *         last access, otherwise {@code null}
	 * @throws IOException
	 *             if the file is not found or cannot be read
	 */
	private byte[] FileContentIfModified {
		get {
			int maxStaleRetries = 5;
			int retries = 0;
			File file = Path.ToFile();
			if (!file.Exists()) {
				LOG.Warn(MessageFormat.Format(JGitText.Get().missingCookieFile, file.GetAbsolutePath()));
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
						if (LOG.IsDebugEnabled()) {
							LOG.Debug(MessageFormat.Format(JGitText.Get().configHandleIsStale, Integer.ValueOf(retries)), e);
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

	/*
	 * Writes all the cookies being maintained in the set being returned by
	 * {@link #getCookies(boolean)} to the underlying file.
	 * <p>
	 * Session-cookies will not be persisted.
	 *
	 * @param url
	 *            url for which to write the cookies (important to derive
	 *            default values for non-explicitly set attributes)
	 * @throws IOException
	 *             if the underlying cookie file could not be read or written or
	 *             a problem with the lock file
	 * @throws InterruptedException
	 *             if the thread is interrupted while waiting for the lock
	 */
	public void Write(URL url) {
		try {
			byte[] cookieFileContent = FileContentIfModified;
			if (cookieFileContent != null) {
				LOG.Debug("Reading the underlying cookie file '{}' " + "as it has been modified since " + "the last access", path);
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
		for (int retryCount = 0; retryCount < LOCK_ACQUIRE_MAX_RETRY_COUNT; retryCount++) {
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
			Thread.Sleep(LOCK_ACQUIRE_RETRY_SLEEP);
		}
		throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotLock, lockFile));
	}

	/*
	 * Writes the given cookies to the file in the Netscape Cookie File Format
	 * (also used by curl).
	 *
	 * @param writer
	 *            the writer to use to persist the cookies
	 * @param cookies
	 *            the cookies to write into the file
	 * @param url
	 *            the url for which to write the cookie (to derive the default
	 *            values for certain cookie attributes)
	 * @param createdAt
	 *            cookie creation time; used to calculate a cookie's expiration
	 *            time
	 * @throws IOException
	 *             if an I/O error occurs
	 */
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
			domain = HTTP_ONLY_PREAMBLE;
		}
		if (cookie.GetDomain() != null) {
			domain += cookie.GetDomain();
		}
		else {
			domain += url.GetHost();
		}
		writer.Write(domain);
		writer.Write(COLUMN_SEPARATOR);
		writer.Write("TRUE");
		//$NON-NLS-1$
		writer.Write(COLUMN_SEPARATOR);
		string path = cookie.GetPath();
		if (path == null) {
			path = url.GetPath();
		}
		writer.Write(path);
		writer.Write(COLUMN_SEPARATOR);
		writer.Write(Boolean.ToString(cookie.GetSecure()).ToUpperCase());
		writer.Write(COLUMN_SEPARATOR);
		string expirationDate;
		// whenCreated field is not accessible in HttpCookie
		expirationDate = Strings.ValueOf(createdAt.GetEpochSecond() + cookie.GetMaxAge());
		writer.Write(expirationDate);
		writer.Write(COLUMN_SEPARATOR);
		writer.Write(cookie.GetName());
		writer.Write(COLUMN_SEPARATOR);
		writer.Write(cookie.GetValue());
		writer.Write(LINE_SEPARATOR);
	}

	/*
	 * Merge the given sets in the following way. All cookies from
	 * {@code cookies1} and {@code cookies2} are contained in the resulting set
	 * which have unique names. If there is a duplicate entry for one name only
	 * the entry from set {@code cookies1} ends up in the resulting set.
	 *
	 * @param cookies1
	 *            first set of cookies
	 * @param cookies2
	 *            second set of cookies
	 *
	 * @return the merged cookies
	 */
	internal static Set<HttpCookie> MergeCookies(Set<HttpCookie> cookies1, Set<HttpCookie> cookies2) {
		Set<HttpCookie> mergedCookies = new LinkedHashSet<HttpCookie>(cookies1);
		if (cookies2 != null) {
			mergedCookies.AddAll(cookies2);
		}
		return mergedCookies;
	}
}
