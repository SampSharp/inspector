using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace SampSharp.Entities.Extensions.Inspector;

/// <summary>
/// Serves the page and its JSON API on localhost.
/// </summary>
internal sealed class InspectorServer : IDisposable
{
    /// <summary>
    /// Required on requests which change something. A page of another origin cannot send it without a preflight, which
    /// is refused.
    /// </summary>
    public const string ModifyHeader = "X-Inspector";

    private const int MaxBodyLength = 64 * 1024;
    private static readonly TimeSpan _mainThreadTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _streamInterval = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan _streamKeepAlive = TimeSpan.FromSeconds(10);

    private readonly InspectorApi _api;
    private readonly ChangeFeed _changes;
    private readonly McpEndpoint _mcp;
    private readonly SynchronizationContext _mainThread;
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _stopping = new();

    // Tells a page that the server has restarted, after which the numbers of the stream start over.
    private readonly string _run = Guid.NewGuid().ToString("N");

    public InspectorServer(InspectorApi api, ChangeFeed changes, SynchronizationContext mainThread, int port)
    {
        _api = api;
        _changes = changes;
        _mcp = new McpEndpoint(api, OnMainThreadAsync, OnMainThreadAsync);
        _mainThread = mainThread;
        _listener.Prefixes.Add($"http://localhost:{port}/");
    }

    public void Start()
    {
        _listener.Start();
        _ = Task.Run(AcceptAsync);
    }

    public void Dispose()
    {
        _stopping.Cancel();
        _listener.Close();
    }

    private async Task AcceptAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;

            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            _ = Task.Run(() => HandleAsync(context));
        }
    }

    private async Task HandleAsync(HttpListenerContext context)
    {
        var request = context.Request;
        var response = context.Response;

        try
        {
            // Refuse other hosts, so a website which resolves its own name to 127.0.0.1 cannot read the entities.
            if (!IPAddress.IsLoopback(request.RemoteEndPoint.Address) ||
                request.Url is not { Host: "localhost" or "127.0.0.1" or "[::1]" })
            {
                response.StatusCode = 403;
                return;
            }

            response.Headers["Cache-Control"] = "no-store";
            response.Headers["X-Content-Type-Options"] = "nosniff";
            response.Headers["Content-Security-Policy"] = "default-src 'self'; img-src data:; frame-ancestors 'none'";

            var segments = request.Url.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

            switch (request.HttpMethod)
            {
                case "GET" when segments is ["api", "stream"]:
                    await StreamAsync(response);
                    break;
                case "GET" when segments is ["mcp"]:
                    // There are no messages from the server to stream.
                    response.StatusCode = 405;
                    break;
                case "POST" when segments is ["mcp"]:
                    await _mcp.HandleAsync(request, response);
                    break;
                case "GET":
                    await GetAsync(request, response, segments);
                    break;
                case "POST":
                    await PostAsync(request, response, segments);
                    break;
                default:
                    response.StatusCode = 405;
                    break;
            }
        }
        catch (TimeoutException)
        {
            response.StatusCode = 503;
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException
                                       or OverflowException or TargetInvocationException or JsonException)
        {
            var actual = e is TargetInvocationException { InnerException: { } inner } ? inner : e;
            response.StatusCode = 400;
            await WriteJsonAsync(response, new { error = actual.Message });
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Inspector: {e}");
            response.StatusCode = 500;
        }
        finally
        {
            try
            {
                response.Close();
            }
            catch (Exception e) when (e is HttpListenerException or IOException or ObjectDisposedException
                                           or InvalidOperationException)
            {
                // The client has gone.
            }
        }
    }

    // Server-sent events which tell the page that there is something new to read.
    private async Task StreamAsync(HttpListenerResponse response)
    {
        response.ContentType = "text/event-stream; charset=utf-8";
        response.SendChunked = true;

        try
        {
            var sent = "";
            var quiet = TimeSpan.Zero;

            while (!_stopping.IsCancellationRequested)
            {
                var state = $"{{\"run\":\"{_run}\",\"events\":{_api.Events.Sequence},\"structure\":{_changes.Structure}}}";
                string? message = null;

                if (state != sent)
                {
                    sent = state;
                    message = $"data: {state}\n\n";
                }
                else if (quiet >= _streamKeepAlive)
                {
                    // A comment, which is also how a closed page is noticed.
                    message = ":\n\n";
                }

                if (message != null)
                {
                    await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(message), _stopping.Token);
                    await response.OutputStream.FlushAsync(_stopping.Token);
                    quiet = TimeSpan.Zero;
                }

                await Task.Delay(_streamInterval, _stopping.Token);
                quiet += _streamInterval;
            }
        }
        catch (Exception e) when (e is HttpListenerException or IOException or ObjectDisposedException
                                       or OperationCanceledException)
        {
            // The page was closed or the server stops.
        }
    }

    private async Task GetAsync(HttpListenerRequest request, HttpListenerResponse response, string[] segments)
    {
        var query = request.QueryString;

        object? result = segments switch
        {
            ["api", "overview"] => await OnMainThreadAsync(_api.ReadOverview),
            ["api", "entities"] => await OnMainThreadAsync(() => _api.Entities.ReadChildren(
                int.TryParse(query["parent"], out var parent) ? parent : null,
                int.TryParse(query["limit"], out var limit) ? limit : EntityReader.PageSize)),
            ["api", "entities", var id] when int.TryParse(id, out var handle) =>
                await OnMainThreadAsync(() => _api.Entities.ReadEntity(handle)),
            ["api", "search"] => await OnMainThreadAsync(() =>
                _api.Entities.Search(query["q"] ?? "", query["type"])),
            ["api", "types"] => await OnMainThreadAsync(_api.ReadComponentTypes),
            ["api", "systems"] => await OnMainThreadAsync(_api.Systems.Read),
            ["api", "timings"] => await OnMainThreadAsync(_api.Timings.Read),
            ["api", "events"] => await OnMainThreadAsync(() =>
                _api.Events.Read(long.TryParse(query["after"], out var after) ? after : 0)),
            _ => null
        };

        if (result != null)
        {
            await WriteJsonAsync(response, result);
            return;
        }

        var (file, contentType) = segments switch
        {
            [] => ("index.html", "text/html"),
            ["app.js"] => ("app.js", "text/javascript"),
            ["app.css"] => ("app.css", "text/css"),
            _ => (null, "")
        };

        if (file == null)
        {
            response.StatusCode = 404;
            return;
        }

        await using var content = typeof(InspectorServer).Assembly.GetManifestResourceStream($"wwwroot/{file}")!;
        response.ContentType = $"{contentType}; charset=utf-8";
        await content.CopyToAsync(response.OutputStream);
    }

    private async Task PostAsync(HttpListenerRequest request, HttpListenerResponse response, string[] segments)
    {
        var origin = request.Headers["Origin"];

        if (!_api.AllowModifications || request.Headers[ModifyHeader] == null ||
            (origin != null && origin != $"http://{request.UserHostName}"))
        {
            response.StatusCode = 403;
            return;
        }

        bool found;

        if (segments is ["api", "entities", var id, "destroy"] && int.TryParse(id, out var handle))
        {
            found = await OnMainThreadAsync(() => _api.Destroy(handle));
        }
        else if (segments is ["api", "entities", var other, "set"] && int.TryParse(other, out var target))
        {
            // The length is not known up front for a chunked request.
            var buffer = new byte[MaxBodyLength + 1];
            var length = await request.InputStream.ReadAtLeastAsync(buffer, buffer.Length, false);

            if (length > MaxBodyLength)
            {
                response.StatusCode = 413;
                return;
            }

            var body = JsonSerializer.Deserialize<SetValueRequest>(buffer.AsSpan(0, length), JsonSerializerOptions.Web)
                       ?? throw new JsonException("The body is empty.");
            found = await OnMainThreadAsync(() => _api.SetValue(target, body));
        }
        else
        {
            found = false;
        }

        response.StatusCode = found ? 204 : 404;
    }

    private Task<T> OnMainThreadAsync<T>(Func<T> action)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        _mainThread.Post(_ =>
        {
            // The request has been answered with an error already, so it must not change anything anymore.
            if (completion.Task.IsCompleted)
            {
                return;
            }

            try
            {
                completion.TrySetResult(action());
            }
            catch (Exception e)
            {
                completion.TrySetException(e);
            }
        }, null);

        return WaitAsync(completion);
    }

    // The server stops ticking while it shuts down.
    private static async Task<T> WaitAsync<T>(TaskCompletionSource<T> completion)
    {
        using var timeout = new CancellationTokenSource(_mainThreadTimeout);
        await using var registration = timeout.Token.Register(() => completion.TrySetException(new TimeoutException()));
        return await completion.Task;
    }

    private static Task WriteJsonAsync(HttpListenerResponse response, object value)
    {
        response.ContentType = "application/json; charset=utf-8";
        return JsonSerializer.SerializeAsync(response.OutputStream, value, value.GetType(), JsonSerializerOptions.Web);
    }
}
