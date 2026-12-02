using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KarimEldamatyWindows;

internal enum ObsRecordingCommand { Status, Start, Stop }

internal static class ObsRecording
{
    private const int MaxMessageBytes = 64 * 1024;
    private static readonly HttpMessageInvoker LoopbackTransport = new(new SocketsHttpHandler
    {
        UseProxy = false, AllowAutoRedirect = false, UseCookies = false
    });

    internal static async Task<string> SendAsync(
        int port, string password, ObsRecordingCommand command, CancellationToken stop)
    {
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        var token = timeout.Token;
        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}"), LoopbackTransport, token);
        var hello = await ReceiveAsync(socket, 0, token);
        if (!hello.TryGetProperty("rpcVersion", out var rpcVersion) || rpcVersion.GetInt32() < 1)
            throw new InvalidDataException("Use OBS WebSocket 5 or later.");
        var identify = new Dictionary<string, object> { ["rpcVersion"] = 1, ["eventSubscriptions"] = 0 };
        if (hello.TryGetProperty("authentication", out var auth))
        {
            if (string.IsNullOrEmpty(password)) throw new InvalidDataException("Enter the password shown in OBS WebSocket Server Settings.");
            identify["authentication"] = AuthenticationResponse(
                password, auth.GetProperty("salt").GetString()!, auth.GetProperty("challenge").GetString()!);
        }
        await SendMessageAsync(socket, 1, identify, token);
        await ReceiveAsync(socket, 2, token);

        var current = await RequestAsync(socket, "GetRecordStatus", token);
        bool active = current.GetProperty("outputActive").GetBoolean();
        if (command == ObsRecordingCommand.Status)
            return active ? "OBS is recording." : "OBS is ready to record.";
        if (command == ObsRecordingCommand.Start)
        {
            if (active) return "OBS is already recording.";
            await RequestAsync(socket, "StartRecord", token);
            return "OBS started recording.";
        }
        if (!active) return "OBS has no active recording.";
        await RequestAsync(socket, "StopRecord", token);
        return "OBS stopped recording. Use File > Show Recordings in OBS to find the video.";
    }

    internal static string AuthenticationResponse(string password, string salt, string challenge)
    {
        static string Hash(string value) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        return Hash(Hash(password + salt) + challenge);
    }

    private static async Task<JsonElement> RequestAsync(ClientWebSocket socket, string type, CancellationToken token)
    {
        var id = Guid.NewGuid().ToString("N");
        await SendMessageAsync(socket, 6, new { requestType = type, requestId = id }, token);
        var response = await ReceiveAsync(socket, 7, token);
        if (response.GetProperty("requestId").GetString() != id || response.GetProperty("requestType").GetString() != type)
            throw new InvalidDataException("OBS did not return a matching recording response.");
        if (!response.GetProperty("requestStatus").GetProperty("result").GetBoolean())
            throw new InvalidDataException("OBS could not complete the recording request. Check its recording settings and available disk space.");
        return response.TryGetProperty("responseData", out var data) ? data : default;
    }

    private static async Task SendMessageAsync(ClientWebSocket socket, int op, object data, CancellationToken token)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new { op, d = data });
        await socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, token);
    }

    private static async Task<JsonElement> ReceiveAsync(ClientWebSocket socket, int expectedOp, CancellationToken token)
    {
        using var message = new MemoryStream();
        var buffer = new byte[4096];
        ValueWebSocketReceiveResult part;
        do
        {
            part = await socket.ReceiveAsync(buffer.AsMemory(), token);
            if (part.MessageType != WebSocketMessageType.Text || message.Length + part.Count > MaxMessageBytes)
                throw new InvalidDataException("OBS closed the recording connection or returned an unexpected message. Check the WebSocket password.");
            message.Write(buffer, 0, part.Count);
        }
        while (!part.EndOfMessage);
        message.Position = 0;
        using var json = JsonDocument.Parse(message);
        var root = json.RootElement;
        if (root.GetProperty("op").GetInt32() != expectedOp)
            throw new InvalidDataException("OBS returned an unexpected recording response.");
        return root.GetProperty("d").Clone();
    }
}
