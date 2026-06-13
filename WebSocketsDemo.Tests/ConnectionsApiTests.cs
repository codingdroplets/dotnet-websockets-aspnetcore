using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace WebSocketsDemo.Tests;

/// <summary>
/// Integration tests for the REST Connections API (/api/connections).
/// These tests don't open actual WebSocket connections — they verify the
/// REST layer that exposes connection metadata and broadcast functionality.
/// </summary>
public sealed class ConnectionsApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public ConnectionsApiTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    // ─── GET /api/connections ───────────────────────────────────────────────────

    [Fact]
    public async Task GetConnections_Returns200_WithEmptyPool()
    {
        var response = await _client.GetAsync("/api/connections");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        var doc  = JsonDocument.Parse(json);

        Assert.Equal(0, doc.RootElement.GetProperty("count").GetInt32());
        Assert.Equal(0, doc.RootElement.GetProperty("connections").GetArrayLength());
    }

    // ─── POST /api/connections/broadcast ───────────────────────────────────────

    [Fact]
    public async Task Broadcast_EmptyMessage_Returns400()
    {
        var payload = new { message = "" };
        var response = await _client.PostAsJsonAsync("/api/connections/broadcast", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Broadcast_ValidMessage_Returns200_WithZeroRecipients()
    {
        // No WebSocket clients are connected in these integration tests,
        // so recipientCount should be 0 but the request should succeed.
        var payload = new { message = "Hello from server!" };
        var response = await _client.PostAsJsonAsync("/api/connections/broadcast", payload);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();
        var doc  = JsonDocument.Parse(json);

        Assert.True(doc.RootElement.GetProperty("sent").GetBoolean());
        Assert.Equal(0, doc.RootElement.GetProperty("recipientCount").GetInt32());
    }

    // ─── /ws endpoint — non-WebSocket request rejected ─────────────────────────

    [Fact]
    public async Task WsEndpoint_PlainHttpRequest_Returns400()
    {
        // Sending a plain HTTP GET to /ws (without the WebSocket upgrade headers)
        // should return 400 Bad Request with an explanation.
        var response = await _client.GetAsync("/ws");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("WebSocket", body, StringComparison.OrdinalIgnoreCase);
    }
}
