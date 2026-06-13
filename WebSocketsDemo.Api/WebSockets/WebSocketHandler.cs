using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace WebSocketsDemo.Api.WebSockets;

/// <summary>
/// Core WebSocket message loop.
/// Handles the lifecycle of a single WebSocket connection:
/// accept → echo messages back → broadcast to all → clean up on close.
/// </summary>
public sealed class WebSocketHandler
{
    private readonly WebSocketConnectionManager _manager;
    private readonly ILogger<WebSocketHandler> _logger;

    public WebSocketHandler(WebSocketConnectionManager manager, ILogger<WebSocketHandler> logger)
    {
        _manager = manager;
        _logger  = logger;
    }

    /// <summary>
    /// Handles a fully upgraded WebSocket connection.
    /// Reads messages in a loop until the client closes the connection.
    /// </summary>
    public async Task HandleAsync(string connectionId, WebSocket webSocket, CancellationToken cancellationToken)
    {
        _logger.LogInformation("WebSocket connected: {ConnectionId}. Total connections: {Count}",
            connectionId, _manager.Count);

        // Notify all OTHER clients that someone joined
        var joinMessage = JsonSerializer.Serialize(new
        {
            type      = "system",
            message   = $"Client {connectionId[..8]} joined.",
            timestamp = DateTime.UtcNow
        });
        await _manager.BroadcastAsync(joinMessage, cancellationToken);

        // ─── Message receive loop ─────────────────────────────────────────────
        var buffer      = new byte[4096];
        var receiveResult = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);

        while (!receiveResult.CloseStatus.HasValue)
        {
            if (receiveResult.MessageType == WebSocketMessageType.Text)
            {
                var incomingText = Encoding.UTF8.GetString(buffer, 0, receiveResult.Count);

                _logger.LogDebug("Received from {ConnectionId}: {Message}", connectionId, incomingText);

                // Echo back to sender with metadata
                var echo = JsonSerializer.Serialize(new
                {
                    type      = "echo",
                    from      = connectionId[..8],
                    message   = incomingText,
                    timestamp = DateTime.UtcNow
                });
                await _manager.SendToAsync(connectionId, echo, cancellationToken);

                // Broadcast the message to all other connected clients
                var broadcast = JsonSerializer.Serialize(new
                {
                    type      = "message",
                    from      = connectionId[..8],
                    message   = incomingText,
                    timestamp = DateTime.UtcNow
                });
                await _manager.BroadcastAsync(broadcast, cancellationToken);
            }

            // Read the next message
            receiveResult = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
        }

        // ─── Clean up on close ────────────────────────────────────────────────
        _manager.RemoveSocket(connectionId);

        await webSocket.CloseAsync(
            receiveResult.CloseStatus.Value,
            receiveResult.CloseStatusDescription,
            cancellationToken);

        _logger.LogInformation("WebSocket disconnected: {ConnectionId}. Remaining connections: {Count}",
            connectionId, _manager.Count);

        // Notify remaining clients
        var leaveMessage = JsonSerializer.Serialize(new
        {
            type      = "system",
            message   = $"Client {connectionId[..8]} left.",
            timestamp = DateTime.UtcNow
        });
        await _manager.BroadcastAsync(leaveMessage, cancellationToken);
    }
}
