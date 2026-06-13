using Microsoft.AspNetCore.Mvc;
using WebSocketsDemo.Api.WebSockets;

namespace WebSocketsDemo.Api.Controllers;

/// <summary>
/// REST API companion to the WebSocket endpoint.
/// Provides observability into active WebSocket connections and allows
/// server-initiated broadcasts without needing a WebSocket client.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public sealed class ConnectionsController : ControllerBase
{
    private readonly WebSocketConnectionManager _manager;
    private readonly ILogger<ConnectionsController> _logger;

    public ConnectionsController(WebSocketConnectionManager manager, ILogger<ConnectionsController> logger)
    {
        _manager = manager;
        _logger  = logger;
    }

    // ─── GET /api/connections ───────────────────────────────────────────────────

    /// <summary>Returns the current number of active WebSocket connections and their IDs.</summary>
    /// <response code="200">Connection summary returned.</response>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetConnections()
    {
        var connections = _manager.ConnectionIds
            .Select(id => new { connectionId = id, shortId = id[..8] + "..." })
            .ToList();

        return Ok(new { count = _manager.Count, connections });
    }

    // ─── POST /api/connections/broadcast ───────────────────────────────────────

    /// <summary>
    /// Broadcasts a server-initiated message to ALL connected WebSocket clients.
    /// Useful for push notifications, alerts, or server announcements.
    /// </summary>
    /// <param name="request">The broadcast payload.</param>
    /// <response code="200">Message broadcasted to all active connections.</response>
    [HttpPost("broadcast")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Broadcast([FromBody] BroadcastRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { error = "Message cannot be empty." });

        var payload = System.Text.Json.JsonSerializer.Serialize(new
        {
            type      = "server-broadcast",
            message   = request.Message,
            timestamp = DateTime.UtcNow
        });

        await _manager.BroadcastAsync(payload, HttpContext.RequestAborted);

        _logger.LogInformation("Server broadcast sent to {Count} clients: {Message}",
            _manager.Count, request.Message);

        return Ok(new { sent = true, recipientCount = _manager.Count });
    }
}

/// <summary>Request body for the broadcast endpoint.</summary>
public sealed record BroadcastRequest(string Message);
