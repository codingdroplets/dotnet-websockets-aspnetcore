using System.Text.Json;
using System.Text.Json.Serialization;
using WebSocketsDemo.Api.WebSockets;

var builder = WebApplication.CreateBuilder(args);

// ──────────────────────────────────────────────────────────────────────────────
// Services
// ──────────────────────────────────────────────────────────────────────────────

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Prevent circular reference errors in entity graphs
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
        // Omit null values from JSON output
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        // Use camelCase for REST convention
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });

// ─── Swagger / OpenAPI ────────────────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

// ─── WebSocket Services ───────────────────────────────────────────────────────
// Singleton: one connection pool and handler shared across all requests
builder.Services.AddSingleton<WebSocketConnectionManager>();
builder.Services.AddSingleton<WebSocketHandler>();

// ──────────────────────────────────────────────────────────────────────────────
// Pipeline
// ──────────────────────────────────────────────────────────────────────────────

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "WebSocketsDemo.Api v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();

// ─── Enable WebSocket middleware ──────────────────────────────────────────────
// IMPORTANT: UseWebSockets() must be called before UseRouting() / MapControllers()
// so the middleware can intercept the HTTP upgrade requests.
app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(30),  // Ping every 30 s to detect dead connections
});

app.UseRouting();

// ─── WebSocket endpoint: ws://host/ws ────────────────────────────────────────
app.Map("/ws", async (HttpContext context) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        // Reject non-WebSocket requests to this endpoint
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync(
            "This endpoint only accepts WebSocket connections. " +
            "Connect with a WebSocket client (e.g. websocat ws://localhost:5289/ws).");
        return;
    }

    // Accept the WebSocket upgrade
    var webSocket   = await context.WebSockets.AcceptWebSocketAsync();
    var handler     = context.RequestServices.GetRequiredService<WebSocketHandler>();
    var manager     = context.RequestServices.GetRequiredService<WebSocketConnectionManager>();
    var connectionId = manager.AddSocket(webSocket);

    // Handle the connection lifecycle (blocks until the client disconnects)
    await handler.HandleAsync(connectionId, webSocket, context.RequestAborted);
});

app.MapControllers();

app.Run();

// Expose the Program class for WebApplicationFactory in integration tests
public partial class Program { }
