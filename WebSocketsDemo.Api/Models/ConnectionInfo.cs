namespace WebSocketsDemo.Api.Models;

/// <summary>Returned by the REST endpoint to describe a connected WebSocket client.</summary>
public sealed record ConnectionInfo(string ConnectionId, string ShortId);

/// <summary>Returned by the connections summary endpoint.</summary>
public sealed record ConnectionsStatus(int Count, IEnumerable<ConnectionInfo> Connections);
