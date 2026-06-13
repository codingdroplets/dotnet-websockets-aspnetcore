using System.Collections.Concurrent;
using System.Net.WebSockets;

namespace WebSocketsDemo.Api.WebSockets;

/// <summary>
/// Manages all active WebSocket connections in a thread-safe dictionary.
/// Allows broadcasting messages to all connected clients or targeting a specific client.
/// </summary>
public sealed class WebSocketConnectionManager
{
    // Thread-safe dictionary: connectionId → WebSocket
    private readonly ConcurrentDictionary<string, WebSocket> _sockets = new();

    /// <summary>Returns the total number of active connections.</summary>
    public int Count => _sockets.Count;

    /// <summary>Returns all connection IDs currently tracked.</summary>
    public IEnumerable<string> ConnectionIds => _sockets.Keys;

    // ─── Registration ────────────────────────────────────────────────────────────

    /// <summary>
    /// Registers a new WebSocket connection and returns its generated connection ID.
    /// </summary>
    public string AddSocket(WebSocket socket)
    {
        var connectionId = Guid.NewGuid().ToString("N"); // e.g. "a1b2c3..."
        _sockets.TryAdd(connectionId, socket);
        return connectionId;
    }

    /// <summary>
    /// Removes a connection by ID. Returns the removed socket (or null if not found).
    /// </summary>
    public WebSocket? RemoveSocket(string connectionId)
    {
        _sockets.TryRemove(connectionId, out var socket);
        return socket;
    }

    // ─── Lookup ──────────────────────────────────────────────────────────────────

    /// <summary>Returns the WebSocket for the given connection ID, or null.</summary>
    public WebSocket? GetSocket(string connectionId)
    {
        _sockets.TryGetValue(connectionId, out var socket);
        return socket;
    }

    // ─── Broadcast ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Broadcasts a text message to all connected clients.
    /// Skips closed or aborted sockets, and removes them from the pool.
    /// </summary>
    public async Task BroadcastAsync(string message, CancellationToken cancellationToken = default)
    {
        var buffer = System.Text.Encoding.UTF8.GetBytes(message);
        var segment = new ArraySegment<byte>(buffer);

        var deadConnections = new List<string>();

        foreach (var (connectionId, socket) in _sockets)
        {
            if (socket.State == WebSocketState.Open)
            {
                try
                {
                    await socket.SendAsync(segment, WebSocketMessageType.Text, true, cancellationToken);
                }
                catch (WebSocketException)
                {
                    // Socket died mid-send — clean up
                    deadConnections.Add(connectionId);
                }
            }
            else
            {
                deadConnections.Add(connectionId);
            }
        }

        // Remove dead connections
        foreach (var id in deadConnections)
            _sockets.TryRemove(id, out _);
    }

    /// <summary>
    /// Sends a text message to a specific connected client by connection ID.
    /// Returns true if sent, false if the connection was not found or not open.
    /// </summary>
    public async Task<bool> SendToAsync(string connectionId, string message, CancellationToken cancellationToken = default)
    {
        if (!_sockets.TryGetValue(connectionId, out var socket))
            return false;

        if (socket.State != WebSocketState.Open)
            return false;

        var buffer = System.Text.Encoding.UTF8.GetBytes(message);
        await socket.SendAsync(new ArraySegment<byte>(buffer), WebSocketMessageType.Text, true, cancellationToken);
        return true;
    }
}
