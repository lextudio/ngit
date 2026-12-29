using System.Net;
using System.Net.Http.Headers;
using System.Runtime.ExceptionServices;
using System.Text;
using NGit;
using NGit.Transport.Http;
using Sharpen;

namespace LeXtudio.EmbeddedGit;

/// <summary>What one command has with its host: output, progress and requests. An exception of the host is kept: NGit makes others of some.</summary>
sealed class Run(GitHost host, CancellationToken cancellationToken) : IDisposable
{
	readonly Decoder output = Encoding.UTF8.GetDecoder(), errors = Encoding.UTF8.GetDecoder();
	readonly MemoryStream waiting = new();
	bool isWaitingForErrors;
	readonly Dictionary<string, AuthenticationHeaderValue> credentials = [];
	/// <summary>Where renamed repositories are now, as the first request of a transfer is told. No other request may follow a redirection.</summary>
	readonly Dictionary<string, string> moved = [];

	CancellationToken Token => cancellationToken;
	public ExceptionDispatchInfo? Failure { get; private set; }
	public bool IsCancelled => Failure != null || cancellationToken.IsCancellationRequested;
	/// <summary>What has come since the command began.</summary>
	public long ReceivedBytes { get; private set; }

	void Call(Action work)
	{
		try {
			if (Failure == null)
				work();
		} catch (Exception e) {
			Failure = ExceptionDispatchInfo.Capture(e);
			throw;
		}
	}

	public void Write(bool isError, ReadOnlySpan<byte> bytes)
	{
		if (isWaitingForErrors != isError)
			Flush();
		isWaitingForErrors = isError;
		waiting.Write(bytes);
		if (waiting.Length > 1 << 14)
			Flush();
	}

	public void Flush(bool isLast = false)
	{
		Decoder decoder = isWaitingForErrors ? errors : output;
		string text = Decode(decoder, waiting.GetBuffer().AsSpan(0, (int)waiting.Length), isLast);
		waiting.SetLength(0);
		if (text.Length > 0)
			Call(() => host.Write?.Invoke(text, isWaitingForErrors));
	}

	static string Decode(Decoder decoder, ReadOnlySpan<byte> bytes, bool isLast)
	{
		var characters = new char[decoder.GetCharCount(bytes, isLast)];
		return new(characters, 0, decoder.GetChars(bytes, characters, isLast));
	}

	public void Progress(string name, string phase, long done, long total, long bytes)
	{
		Flush(); // What was said before comes first.
		Call(() => host.Progress?.Invoke(new(name, phase, done, total, bytes)));
	}

	public byte[] ReadInput()
	{
		var all = new MemoryStream();
		Call(() => host.Input?.CopyTo(all));
		return all.ToArray();
	}

	/// <summary>Asks a server. Any answer but "OK" ends the command.</summary>
	public (HttpResponseMessage Answer, Stream Content) Ask(string method, Uri address, byte[] body, IEnumerable<KeyValuePair<string, string>> headers)
	{
		string service = address.Segments[^1], whole = address.AbsoluteUri;
		string request = (service == "refs" ? "/info/" : "/") + service + address.Query, repository = whole.EndsWith(request, StringComparison.Ordinal) ? whole[..^request.Length] : whole;
		var uri = repository != whole && moved.TryGetValue(repository, out string? now) ? new Uri(now + request) : address;
		(HttpResponseMessage, Stream) result = default;
		string? reason = null;
		Call(() => {
			credentials.TryGetValue(uri.Authority, out var credential);
			HttpResponseMessage answer = Send(method, uri, body, headers, credential);
			if (answer.StatusCode == HttpStatusCode.Unauthorized && credential == null && host.GetCredential?.Invoke(uri) is { } user) {
				answer.Dispose();
				credentials[uri.Authority] = credential = new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user.UserName}:{user.Password}")));
				answer = Send(method, uri, body, headers, credential);
			}
			if (answer.StatusCode == HttpStatusCode.OK) {
				if (repository != whole && answer.RequestMessage?.RequestUri is { } last && last != uri && last.AbsoluteUri.EndsWith(request, StringComparison.Ordinal))
					moved[repository] = last.AbsoluteUri[..^request.Length];
				result = (answer, new Counted(this, answer.Content.ReadAsStream(cancellationToken)));
				return;
			}
			reason = answer.StatusCode switch {
				HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => $"{uri.Host} does not let you do this. Is the repository there, and are you signed in?",
				HttpStatusCode.NotFound => "the repository was not found",
				var status => $"{uri.Host} answered {(int)status} {answer.ReasonPhrase}",
			};
			answer.Dispose();
		});
		return reason == null ? result : throw new CommandException(128, "fatal: " + reason);
	}

	HttpResponseMessage Send(string method, Uri uri, byte[] body, IEnumerable<KeyValuePair<string, string>> headers, AuthenticationHeaderValue? credential)
	{
		using var request = new HttpRequestMessage(new(method), uri);
		if (method == "POST")
			request.Content = new ByteArrayContent(body);
		foreach (var (name, value) in headers) {
			if (!request.Headers.TryAddWithoutValidation(name, value))
				request.Content?.Headers.TryAddWithoutValidation(name, value);
		}
		request.Headers.UserAgent.ParseAdd("git/2.0"); // GitHub answers other programs with a page.
		request.Headers.Authorization = credential;
		// Not Client.Send: some handlers of mobile systems do not have it.
		return Task.Run(() => host.Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken), cancellationToken).GetAwaiter().GetResult();
	}

	sealed class Counted(Run run, Stream from) : Stream
	{
		public override int Read(byte[] buffer, int offset, int count)
		{
			run.Token.ThrowIfCancellationRequested();
			int read = from.Read(buffer, offset, count);
			run.ReceivedBytes += read;
			return read;
		}
		protected override void Dispose(bool isDisposing) => from.Dispose();
		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => false;
		public override long Length => throw new NotSupportedException();
		public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
		public override void Flush() { }
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
	}

	public void Dispose() => waiting.Dispose();
}

sealed class ConnectionFactory(Run run) : HttpConnectionFactory
{
	public HttpConnection Create(URL address) => new Connection(run, address);
	public HttpConnection Create(URL address, Proxy proxy) => new Connection(run, address); // The host's client knows it.
}

/// <summary>One request of NGit, which the host's client makes.</summary>
sealed class Connection(Run run, URL address) : HttpConnection
{
	readonly Dictionary<string, string> headers = new(StringComparer.OrdinalIgnoreCase);
	readonly ByteArrayOutputStream body = new();
	string method = "GET";
	(HttpResponseMessage Answer, Stream Content)? result;

	HttpResponseMessage Answer => (result ??= run.Ask(method, new(address.ToString()), body.ToByteArray(), headers)).Answer;

	public void Connect() => _ = Answer;
	public int GetResponseCode() => (int)Answer.StatusCode;
	public string GetResponseMessage() => Answer.ReasonPhrase;
	public InputStream GetInputStream() => new NetInputStream(Answer is null ? null : result!.Value.Content);
	public OutputStream GetOutputStream() => body;
	public URL GetURL() => address;
	public string GetRequestMethod() => method;
	public void SetRequestMethod(string method) => this.method = method;
	public void SetRequestProperty(string key, string value)
	{
		if (!key.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase) && !key.Equals("User-Agent", StringComparison.OrdinalIgnoreCase) && !key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
			headers[key] = value;
	}

	IEnumerable<string> Find(string name) => Answer.Headers.TryGetValues(name, out var values) || Answer.Content.Headers.TryGetValues(name, out values) ? values : [];
	public string GetHeaderField(string name) => Find(name).FirstOrDefault();
	public Sharpen.List<string> GetHeaderFields(string name) => Arrays.AsList(Find(name).ToArray());
	public Map<string, Sharpen.List<string>> GetHeaderFields()
	{
		var all = new LinkedHashMap<string, Sharpen.List<string>>();
		foreach (var (name, values) in Answer.Headers.Concat(Answer.Content.Headers))
			all.Put(name, Arrays.AsList(values.ToArray()));
		return all;
	}
	public string GetContentType() => GetHeaderField("Content-Type");
	public int GetContentLength() => (int)(Answer.Content.Headers.ContentLength ?? -1);

	public bool UsingProxy() => false;
	public void SetUseCaches(bool uses) { }
	public void SetConnectTimeout(int timeout) { }
	public void SetReadTimeout(int timeout) { }
	public void SetInstanceFollowRedirects(bool follows) { }
	public void SetDoOutput(bool does) { }
	public void SetFixedLengthStreamingMode(int length) { }
	public void SetChunkedStreamingMode(int length) { }
	public void Configure(KeyManager[] keys, TrustManager[] trusts, SecureRandom random) { }
	public void SetHostnameVerifier(HostnameVerifier verifier) { }
}
