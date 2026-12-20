using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using ScmEvents.ServiceA.Services;

namespace ScmEvents.ServiceA.Endpoints;

public static class BookingWebSocketEndpoint
{
    public static IEndpointRouteBuilder MapBookingWebSocket(this IEndpointRouteBuilder app)
    {
        app.Map("/ws/bookings", async (HttpContext ctx, BookingEventHub hub) =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest)
            {
                ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                await ctx.Response.WriteAsync("WebSocket connection expected.");
                return;
            }

            using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
            var clientId = hub.Register(socket);
            var buffer = new byte[4096];

            try
            {
                while (socket.State == WebSocketState.Open && !ctx.RequestAborted.IsCancellationRequested)
                {
                    var result = await socket.ReceiveAsync(buffer, ctx.RequestAborted);
                    if (result.MessageType == WebSocketMessageType.Close) break;

                    var msg = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    string responseJson;
                    try
                    {
                        using var doc = JsonDocument.Parse(msg);
                        var root = doc.RootElement;
                        var action = root.TryGetProperty("action", out var a) ? a.GetString() : null;
                        var resourceId = root.TryGetProperty("resourceId", out var r) ? r.GetString() : null;

                        if (!string.Equals(action, "subscribe", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(resourceId))
                        {
                            responseJson = JsonSerializer.Serialize(new { type = "error", message = "Expected JSON: {\"action\":\"subscribe\",\"resourceId\":\"...\"}" });
                        }
                        else
                        {
                            hub.Subscribe(clientId, resourceId);
                            responseJson = JsonSerializer.Serialize(new { type = "ack", subscribed = resourceId.Trim() });
                        }
                    }
                    catch
                    {
                        responseJson = JsonSerializer.Serialize(new { type = "error", message = "Invalid JSON message." });
                    }

                    var outBytes = Encoding.UTF8.GetBytes(responseJson);
                    await socket.SendAsync(outBytes, WebSocketMessageType.Text, true, ctx.RequestAborted);
                }
            }
            finally
            {
                await hub.UnregisterAsync(clientId);
            }
        });

        return app;
    }
}
