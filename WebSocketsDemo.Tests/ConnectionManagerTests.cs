using System.Net.WebSockets;
using WebSocketsDemo.Api.WebSockets;
using Xunit;

namespace WebSocketsDemo.Tests;

/// <summary>
/// Unit tests for WebSocketConnectionManager — connection registration,
/// lookup, removal, and broadcast/send behaviour.
/// </summary>
public sealed class ConnectionManagerTests
{
    // ─── Helpers ─────────────────────────────────────────────────────────────────

    /// <summary>Creates a connected pair of in-process WebSockets for testing.</summary>
    private static (WebSocket Client, WebSocket Server) CreateWebSocketPair()
    {
        // WebSocket.CreateClientWebSocket / CreateFromStream are not suitable for unit tests.
        // Use a pair created from a ClientWebSocket connected to a local listener instead.
        // For simplicity in this unit test, we use TestWebSocket stubs.
        var ws1 = new StubWebSocket(WebSocketState.Open);
        var ws2 = new StubWebSocket(WebSocketState.Open);
        return (ws1, ws2);
    }

    // ─── Tests ───────────────────────────────────────────────────────────────────

    [Fact]
    public void AddSocket_ReturnsUniqueConnectionId()
    {
        var manager = new WebSocketConnectionManager();
        var (ws1, ws2) = CreateWebSocketPair();

        var id1 = manager.AddSocket(ws1);
        var id2 = manager.AddSocket(ws2);

        Assert.NotEqual(id1, id2);
        Assert.Equal(2, manager.Count);
    }

    [Fact]
    public void AddSocket_IncreasesCount()
    {
        var manager = new WebSocketConnectionManager();
        Assert.Equal(0, manager.Count);

        var (ws, _) = CreateWebSocketPair();
        manager.AddSocket(ws);

        Assert.Equal(1, manager.Count);
    }

    [Fact]
    public void RemoveSocket_DecreasesCount()
    {
        var manager = new WebSocketConnectionManager();
        var (ws, _) = CreateWebSocketPair();

        var id = manager.AddSocket(ws);
        Assert.Equal(1, manager.Count);

        manager.RemoveSocket(id);
        Assert.Equal(0, manager.Count);
    }

    [Fact]
    public void RemoveSocket_UnknownId_ReturnsNull()
    {
        var manager = new WebSocketConnectionManager();

        var result = manager.RemoveSocket("nonexistent-id");

        Assert.Null(result);
    }

    [Fact]
    public void GetSocket_ReturnsRegisteredSocket()
    {
        var manager = new WebSocketConnectionManager();
        var (ws, _) = CreateWebSocketPair();

        var id = manager.AddSocket(ws);
        var found = manager.GetSocket(id);

        Assert.Same(ws, found);
    }

    [Fact]
    public void GetSocket_UnknownId_ReturnsNull()
    {
        var manager = new WebSocketConnectionManager();

        var result = manager.GetSocket("does-not-exist");

        Assert.Null(result);
    }

    [Fact]
    public void ConnectionIds_ReturnsAllRegisteredIds()
    {
        var manager = new WebSocketConnectionManager();
        var (ws1, ws2) = CreateWebSocketPair();

        var id1 = manager.AddSocket(ws1);
        var id2 = manager.AddSocket(ws2);

        var ids = manager.ConnectionIds.ToList();

        Assert.Contains(id1, ids);
        Assert.Contains(id2, ids);
    }

    [Fact]
    public async Task SendToAsync_UnknownId_ReturnsFalse()
    {
        var manager = new WebSocketConnectionManager();

        var result = await manager.SendToAsync("ghost-id", "hello");

        Assert.False(result);
    }

    [Fact]
    public async Task SendToAsync_ClosedSocket_ReturnsFalse()
    {
        var manager = new WebSocketConnectionManager();
        var closedWs = new StubWebSocket(WebSocketState.Closed);
        var id = manager.AddSocket(closedWs);

        var result = await manager.SendToAsync(id, "hello");

        Assert.False(result);
    }
}

/// <summary>
/// Minimal WebSocket stub for unit testing.
/// Allows controlling the State property without a real network connection.
/// </summary>
internal sealed class StubWebSocket : WebSocket
{
    private readonly WebSocketState _state;

    public StubWebSocket(WebSocketState state) => _state = state;

    public override WebSocketState State => _state;

    // We don't need real implementations for unit tests — only State is checked.
    public override void Abort() { }
    public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
    public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
    public override void Dispose() { }

    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken)
        => Task.FromResult(new WebSocketReceiveResult(0, WebSocketMessageType.Close, true, WebSocketCloseStatus.NormalClosure, null));

    // For Open sockets, we capture the sent data; for others we do nothing
    public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
        => _state == WebSocketState.Open ? Task.CompletedTask : Task.FromException(new WebSocketException("Socket not open"));

    public override WebSocketCloseStatus? CloseStatus => null;
    public override string? CloseStatusDescription => null;
    public override string? SubProtocol => null;
}
