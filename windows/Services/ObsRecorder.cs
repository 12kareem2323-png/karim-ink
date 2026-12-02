using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KarimEldamatyWindows;

/// OBS WebSocket 5 runs on the same PC and keeps ownership of capture sources and files.
internal static class ObsRecorder
{
    internal enum Action { Check, Start, Stop }
    internal sealed record Status(bool Active, string? OutputPath = null);

    internal static async Task<Status> ControlAsync(int port, string password, Action action, CancellationToken cancel = default)
    {
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var token = timeout.Token;
        using var socket = new ClientWebSocket();
        socket.Options.AddSubProtocol("obswebsocket.json");
        await socket.ConnectAsync(new UriBuilder("ws", "127.0.0.1", port).Uri, token);
        var hello = await ReceiveAsync(socket, 0, token);
        if (hello.GetProperty("rpcVersion").GetInt32() < 1)
            throw new InvalidDataException("Velin requires OBS WebSocket 5.");

        var identify = new Dictionary<string, object> { ["rpcVersion"] = 1, ["eventSubscriptions"] = 0 };
        if (hello.TryGetProperty("authentication", out var challenge))
        {
            if (password.Length == 0) throw new InvalidOperationException("Enter the WebSocket password from OBS.");
            var secret = Hash(password + challenge.GetProperty("salt").GetString());
            identify["authentication"] = Hash(secret + challenge.GetProperty("challenge").GetString());
        }
        await SendAsync(socket, new { op = 1, d = identify }, token);
        await ReceiveAsync(socket, 2, token);

        var state = await RequestAsync(socket, "GetRecordStatus", token);
        var active = state.GetProperty("outputActive").GetBoolean();
        if (action == Action.Start && !active)
        {
            await RequestAsync(socket, "StartRecord", token);
            return new(true);
        }
        if (action == Action.Stop && active)
        {
            var result = await RequestAsync(socket, "StopRecord", token);
            return new(false, result.TryGetProperty("outputPath", out var path) ? path.GetString() : null);
        }
        return new(active);
    }

    private static string Hash(string value) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static Task SendAsync(ClientWebSocket socket, object message, CancellationToken token) =>
        socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(message)), WebSocketMessageType.Text, true, token);

    private static async Task<JsonElement> RequestAsync(ClientWebSocket socket, string name, CancellationToken token)
    {
        var id = Guid.NewGuid().ToString("N");
        await SendAsync(socket, new { op = 6, d = new { requestType = name, requestId = id } }, token);
        var response = await ReceiveAsync(socket, 7, token);
        if (response.GetProperty("requestId").GetString() != id || response.GetProperty("requestType").GetString() != name)
            throw new InvalidDataException("OBS returned an unexpected request response.");
        if (!response.GetProperty("requestStatus").GetProperty("result").GetBoolean())
            throw new InvalidOperationException($"OBS could not complete {name}. Check the recording settings in OBS.");
        return response.TryGetProperty("responseData", out var data) ? data : default;
    }

    private static async Task<JsonElement> ReceiveAsync(ClientWebSocket socket, int expected, CancellationToken token)
    {
        const int limit = 64 * 1024;
        var buffer = new byte[4096];
        using var message = new MemoryStream();
        while (true)
        {
            var part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
            if (part.MessageType == WebSocketMessageType.Close)
                throw new InvalidOperationException((int?)part.CloseStatus == 4009
                    ? "OBS rejected the WebSocket password." : "OBS closed the connection.");
            if (part.MessageType != WebSocketMessageType.Text || message.Length + part.Count > limit)
                throw new InvalidDataException("OBS sent an unsupported WebSocket response.");
            message.Write(buffer, 0, part.Count);
            if (part.EndOfMessage) break;
        }
        using var json = JsonDocument.Parse(message.ToArray());
        if (json.RootElement.GetProperty("op").GetInt32() != expected)
            throw new InvalidDataException("OBS sent an unexpected WebSocket message.");
        return json.RootElement.GetProperty("d").Clone();
    }
}
