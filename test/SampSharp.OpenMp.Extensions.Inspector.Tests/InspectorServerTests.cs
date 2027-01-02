using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;

namespace SampSharp.Entities.Extensions.Inspector.Tests;

public class InspectorServerTests : IDisposable
{
    private readonly IEntityManager _manager = Fakes.CreateEntityManager();
    private readonly InspectorOptions _options = new();
    private readonly InspectorServer _server;
    private readonly HttpClient _client;
    private readonly Wallet _wallet;
    private readonly ChangeFeed _changes = new();

    public InspectorServerTests()
    {
        var port = FreePort();
        _wallet = _manager.AddComponent<Wallet>(EntityId.NewEntityId());
        _changes.Attach(Fakes.CreateEventDispatcher(_manager, new object()));
        _server = new InspectorServer(Fakes.CreateApi(_manager, _options), _changes, new SynchronizationContext(), port);
        _server.Start();
        _client = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}/") };
    }

    public void Dispose()
    {
        _client.Dispose();
        _server.Dispose();
    }

    [Theory]
    [InlineData("/", "SampSharp")]
    [InlineData("/app.js", "refresh")]
    [InlineData("/app.css", "color-scheme")]
    [InlineData("/api/entities", "Wallet")]
    [InlineData("/api/search?q=hunter", "Wallet")]
    [InlineData("/api/types", "Wallet")]
    [InlineData("/api/overview", "\"entities\":1")]
    public async Task Get_should_serve(string path, string expected)
    {
        var response = await _client.GetStringAsync(path, TestContext.Current.CancellationToken);

        response.ShouldContain(expected);
    }

    [Fact]
    public async Task Get_should_return_not_found_for_an_unknown_entity()
    {
        var response = await _client.GetAsync("/api/entities/99", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_should_refuse_another_host()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/entities");
        request.Headers.Host = "evil.example";

        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.IsSuccessStatusCode.ShouldBeFalse();
    }

    [Theory]
    [InlineData(false, true, null, HttpStatusCode.Forbidden)]
    [InlineData(true, false, null, HttpStatusCode.Forbidden)]
    [InlineData(true, true, "http://evil.example", HttpStatusCode.Forbidden)]
    [InlineData(true, true, null, HttpStatusCode.NoContent)]
    public async Task Post_should_only_change_what_is_allowed(bool allowed, bool header, string? origin,
        HttpStatusCode expected)
    {
        var token = TestContext.Current.CancellationToken;
        _options.AllowModifications = allowed;
        await _client.GetStringAsync("/api/entities", token);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/entities/1/set");
        request.Content = JsonContent.Create(new SetValueRequest(typeof(Wallet).FullName!, 0, "Money", "1"));

        if (header)
        {
            request.Headers.Add(InspectorServer.ModifyHeader, "1");
        }

        if (origin != null)
        {
            request.Headers.Add("Origin", origin);
        }

        var response = await _client.SendAsync(request, token);

        response.StatusCode.ShouldBe(expected);
        _wallet.Money.ShouldBe(expected == HttpStatusCode.NoContent ? 1 : 5000);
    }

    [Fact]
    public async Task Stream_should_announce_an_added_component()
    {
        var token = TestContext.Current.CancellationToken;
        await using var stream = await _client.GetStreamAsync("/api/stream", token);
        using var reader = new StreamReader(stream);
        var first = await ReadData(reader, token);

        _manager.AddComponent<Wallet>(EntityId.NewEntityId());
        var second = await ReadData(reader, token);

        first.ShouldEndWith("\"events\":0,\"structure\":0}");
        second.ShouldEndWith("\"events\":0,\"structure\":1}");
    }

    private static async Task<string> ReadData(StreamReader reader, CancellationToken token)
    {
        while (await reader.ReadLineAsync(token) is { } line)
        {
            if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                return line;
            }
        }

        throw new EndOfStreamException();
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
