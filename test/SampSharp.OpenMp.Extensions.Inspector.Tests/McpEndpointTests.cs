using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace SampSharp.Entities.Extensions.Inspector.Tests;

public class McpEndpointTests : IDisposable
{
    private readonly IEntityManager _manager = Fakes.CreateEntityManager();
    private readonly InspectorOptions _options = new();
    private readonly InspectorServer _server;
    private readonly HttpClient _client;
    private readonly Wallet _wallet;

    public McpEndpointTests()
    {
        var port = FreePort();
        _wallet = _manager.AddComponent<Wallet>(EntityId.NewEntityId());
        _server = new InspectorServer(Fakes.CreateApi(_manager, _options), new ChangeFeed(),
            new SynchronizationContext(), port);
        _server.Start();
        _client = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}/") };
    }

    public void Dispose()
    {
        _client.Dispose();
        _server.Dispose();
    }

    [Fact]
    public async Task Initialize_should_accept_the_version_of_the_client()
    {
        var (_, body) = await Send("initialize", """{"protocolVersion":"2025-06-18"}""");

        body!["result"]!["protocolVersion"]!.GetValue<string>().ShouldBe("2025-06-18");
        body["result"]!["capabilities"]!["tools"].ShouldNotBeNull();
    }

    [Fact]
    public async Task Notification_should_be_accepted_without_a_body()
    {
        using var content = Json("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");

        var response = await _client.PostAsync("/mcp", content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public async Task Tools_should_only_change_what_is_allowed(bool allowed, bool header, bool expected)
    {
        _options.AllowModifications = allowed;

        var (_, list) = await Send("tools/list", "{}", header: header);
        await Call("list_entities", "{}", header);
        var (_, result) = await Call("set_value",
            $$"""{"handle":1,"component":"{{typeof(Wallet).FullName}}","member":"Money","value":"1"}""", header);

        list!["result"]!["tools"]!.ToJsonString().Contains("set_value").ShouldBe(expected);
        (result!["error"] == null).ShouldBe(expected);
        _wallet.Money.ShouldBe(expected ? 1 : 5000);
    }

    [Fact]
    public async Task Call_should_return_the_entity()
    {
        await Call("list_entities", "{}");

        var (_, body) = await Call("get_entity", """{"handle":1}""");

        body!["result"]!["content"]![0]!["text"]!.GetValue<string>().ShouldContain("\"value\":\"5000\"");
    }

    [Theory]
    [InlineData("get_entity", """{"handle":99}""")]
    [InlineData("get_entity", """{"handle":"one"}""")]
    [InlineData("get_entity", "{}")]
    public async Task Call_should_report_a_tool_error(string tool, string arguments)
    {
        var (_, body) = await Call(tool, arguments);

        body!["result"]!["isError"]!.GetValue<bool>().ShouldBeTrue();
    }

    [Theory]
    [InlineData("2026-07-28", "server/discover", HttpStatusCode.OK, null)]
    [InlineData("2026-07-28", "unknown", HttpStatusCode.NotFound, -32601)]
    [InlineData("2099-01-01", "server/discover", HttpStatusCode.BadRequest, -32022)]
    public async Task Request_without_a_handshake_should_be_answered(string version, string method,
        HttpStatusCode status, int? error)
    {
        var (response, body) = await Send(method, ModernParameters(version),
            headers: [("MCP-Protocol-Version", version), ("Mcp-Method", method)]);

        response.StatusCode.ShouldBe(status);
        body!["error"]?["code"]?.GetValue<int?>().ShouldBe(error);
    }

    [Fact]
    public async Task Request_should_be_refused_when_the_headers_differ_from_the_body()
    {
        var (response, body) = await Send("tools/list", ModernParameters("2026-07-28"),
            headers: [("MCP-Protocol-Version", "2026-07-28"), ("Mcp-Method", "tools/call")]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        body!["error"]!["code"]!.GetValue<int>().ShouldBe(-32020);
    }

    [Theory]
    [InlineData("application/json", "http://evil.example", HttpStatusCode.Forbidden)]
    [InlineData("text/plain", null, HttpStatusCode.UnsupportedMediaType)]
    public async Task Request_of_another_page_should_be_refused(string type, string? origin, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp");
        request.Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"ping"}""",
            Encoding.UTF8, new MediaTypeHeaderValue(type));

        if (origin != null)
        {
            request.Headers.Add("Origin", origin);
        }

        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expected);
    }

    private static string ModernParameters(string version)
    {
        return "{\"_meta\":{\"io.modelcontextprotocol/protocolVersion\":\"" + version + "\",\"io.modelcontextprotocol/clientCapabilities\":{}}}";
    }

    private static StringContent Json(string content)
    {
        return new StringContent(content, Encoding.UTF8, "application/json");
    }

    private Task<(HttpResponseMessage Response, JsonNode? Body)> Call(string tool, string arguments,
        bool header = false)
    {
        return Send("tools/call", $$"""{"name":"{{tool}}","arguments":{{arguments}}}""", header);
    }

    private async Task<(HttpResponseMessage Response, JsonNode? Body)> Send(string method, string parameters,
        bool header = false, (string Name, string Value)[]? headers = null)
    {
        var token = TestContext.Current.CancellationToken;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp");
        request.Content = Json($$"""{"jsonrpc":"2.0","id":1,"method":"{{method}}","params":{{parameters}}}""");

        foreach (var (name, value) in headers ?? [])
        {
            request.Headers.Add(name, value);
        }

        if (header)
        {
            request.Headers.Add(InspectorServer.ModifyHeader, "1");
        }

        var response = await _client.SendAsync(request, token);
        var body = await response.Content.ReadAsStringAsync(token);

        return (response, JsonNode.Parse(body));
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
