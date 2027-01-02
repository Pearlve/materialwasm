using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace MaterialWasm;

/// <summary>
/// One request through the page that streams its answer in chunks. The page
/// reports the status and the headers first, then each part of the body as it
/// arrives, so a large answer is read without holding all of it in memory.
/// </summary>
internal sealed class DomFetchSession : IDisposable
{
    private readonly object _gate = new();
    private int _id;
    private string _url = string.Empty;
    private bool _headersReady;
    private bool _done;
    private int _status;
    // 0 is no failure, 1 is a stopped request and 2 is a network failure.
    private int _failure;
    private bool _canceled;
    private bool _closed;
    private string? _headerText;
    private TaskCompletionSource<bool>? _wake;
    private int _version;

    public int Status
    {
        get { lock (_gate) return _status; }
    }

    public string Headers
    {
        get
        {
            string? text;
            bool ready;
            bool closed;
            int id;
            lock (_gate)
            {
                text = _headerText;
                ready = _headersReady;
                closed = _closed;
                id = _id;
            }

            if (text is null && ready && !closed && id != 0)
            {
                var fetched = MainThreadSynchronizationContext.RunOnMain(() => DomBackend.FetchHeaders(id));
                lock (_gate)
                {
                    _headerText ??= fetched;
                    text = _headerText;
                }
            }

            return text ?? string.Empty;
        }
    }

    public static DomFetchSession? Start(string method, string url, byte[]? body, string headers, bool cookie)
    {
        var session = new DomFetchSession { _url = url };
        var id = MainThreadSynchronizationContext.RunOnMain(
            () => DomBackend.FetchStart(method, url, body, headers, cookie, session.OnEvent));
        if (id == 0) return null;

        lock (session._gate) session._id = id;
        return session;
    }

    /// <summary>
    /// Starts a request and gives the whole answer to a callback once its body
    /// ends, for callers that do not stream.
    /// </summary>
    public static void FetchAll(string method, string url, byte[]? body, string headers, bool cookie,
                                Action<int, byte[], string> done)
    {
        var session = Start(method, url, body, headers, cookie);
        if (session is null)
        {
            done(0, Array.Empty<byte>(), string.Empty);
            return;
        }

        _ = CompleteAsync(session, done);
    }

    private static async Task CompleteAsync(DomFetchSession session, Action<int, byte[], string> done)
    {
        try
        {
            await session.WaitForHeadersAsync(CancellationToken.None);
            var contentType = session.Header("content-type");
            using var stream = session.OpenRead();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            done(session.Status, memory.ToArray(), contentType);
        }
        catch (Exception)
        {
            done(0, Array.Empty<byte>(), string.Empty);
        }
        finally
        {
            session.Dispose();
        }
    }

    /// <summary>The value of one response header, or an empty string.</summary>
    public string Header(string name)
    {
        var headers = Headers;
        if (headers.Length == 0) return string.Empty;

        foreach (var line in headers.Split('\n'))
        {
            var at = line.IndexOf(':');
            if (at <= 0) continue;
            if (line.Substring(0, at).Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return line.Substring(at + 1).Trim();
            }
        }

        return string.Empty;
    }

    public async Task WaitForHeadersAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var registration = cancellationToken.Register(static state => ((DomFetchSession)state!).Cancel(), this);

        while (true)
        {
            int version;
            lock (_gate)
            {
                if (_headersReady || _failure != 0 || _canceled || _closed) break;
                version = _version;
            }

            await WaitAsync(version);
            cancellationToken.ThrowIfCancellationRequested();
        }

        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_closed) throw new ObjectDisposedException(nameof(DomFetchSession));
            if (_failure == 1 || _canceled) throw new OperationCanceledException(cancellationToken);
            if (_failure != 0) throw new HttpRequestException("The request did not complete: " + _url);
        }
    }

    public async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        if (count <= 0) return 0;
        cancellationToken.ThrowIfCancellationRequested();
        using var registration = cancellationToken.Register(static state => ((DomFetchSession)state!).Cancel(), this);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int id;
            bool closed;
            bool done;
            int failure;
            bool canceled;
            int version;
            lock (_gate)
            {
                id = _id;
                closed = _closed;
                done = _done;
                failure = _failure;
                canceled = _canceled;
                version = _version;
            }

            if (closed) throw new ObjectDisposedException(nameof(DomFetchStream));
            if (failure == 1 || canceled) throw new OperationCanceledException(cancellationToken);
            if (failure != 0) throw new HttpRequestException("The response did not complete: " + _url);

            if (id != 0)
            {
                var read = MainThreadSynchronizationContext.RunOnMain(
                    () => DomBackend.FetchRead(id, buffer, offset, count));
                if (read > 0) return read;
            }

            if (done)
            {
                Close();
                return 0;
            }

            await WaitAsync(version);
        }
    }

    public Stream OpenRead() => new DomFetchStream(this);

    /// <summary>Stops the request in the page without letting the answer go.</summary>
    public void Cancel()
    {
        int id;
        lock (_gate)
        {
            if (_canceled || _closed) return;
            _canceled = true;
            _version++;
            id = _id;
        }

        if (id != 0) MainThreadSynchronizationContext.RunOnMain(() => DomBackend.FetchCancel(id));
        Wake();
    }

    private void OnEvent(int kind, int value)
    {
        lock (_gate)
        {
            switch (kind)
            {
                case 0:
                    _status = value;
                    _headersReady = true;
                    break;
                case 2:
                    _done = true;
                    break;
                case 3:
                    _failure = value == 1 ? 1 : 2;
                    _done = true;
                    break;
            }

            _version++;
        }

        Wake();
    }

    private Task WaitAsync(int version)
    {
        lock (_gate)
        {
            if (_version != version) return Task.CompletedTask;
            _wake ??= new TaskCompletionSource<bool>();
            return _wake.Task;
        }
    }

    private void Wake()
    {
        TaskCompletionSource<bool>? wake;
        lock (_gate)
        {
            wake = _wake;
            _wake = null;
        }

        wake?.TrySetResult(true);
    }

    private void Close()
    {
        int id;
        lock (_gate)
        {
            if (_closed) return;
            _closed = true;
            _version++;
            id = _id;
        }

        if (id != 0) MainThreadSynchronizationContext.RunOnMain(() => DomBackend.FetchClose(id));
        Wake();
    }

    public void Dispose() => Close();
}

/// <summary>The body of one streamed browser answer, as a .NET stream.</summary>
internal sealed class DomFetchStream : Stream
{
    private readonly DomFetchSession _session;

    public DomFetchStream(DomFetchSession session) => _session = session;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException("Read the answer with ReadAsync.");

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        _session.ReadAsync(buffer, offset, count, cancellationToken);

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) _session.Dispose();
        base.Dispose(disposing);
    }
}
