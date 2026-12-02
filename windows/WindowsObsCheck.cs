using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KarimEldamatyWindows;

internal static class WindowsObsCheck
{
    internal static async Task RunAsync()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(18));
        var token = deadline.Token;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        const string password = "Velin synthetic OBS check";
        var server = SimulateObsAsync(listener, password, token);
        try
        {
            var ready = await ObsRecorder.ControlAsync(port, password, ObsRecorder.Action.Check, token);
            var started = await ObsRecorder.ControlAsync(port, password, ObsRecorder.Action.Start, token);
            var stopped = await ObsRecorder.ControlAsync(port, password, ObsRecorder.Action.Stop, token);
            if (ready.Active || !started.Active || stopped.Active || stopped.OutputPath != "Synthetic lesson.mkv")
                throw new InvalidOperationException("OBS recording status did not follow the Start and Stop requests.");
            await server;
        }
        finally
        {
            await deadline.CancelAsync();
            try { await server; }
            catch (OperationCanceledException) { }
        }
    }

    private static async Task SimulateObsAsync(TcpListener listener, string password, CancellationToken token)
    {
        bool active = false;
        for (int connection = 0; connection < 3; connection++)
        {
            using var client = await listener.AcceptTcpClientAsync(token);
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
            string? key = null;
            while (await reader.ReadLineAsync(token) is { Length: > 0 } line)
                if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase)) key = line[18..].Trim();
            if (key is null) throw new InvalidOperationException("OBS test did not receive a WebSocket upgrade.");
            var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                $"HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Accept: {accept}\r\nSec-WebSocket-Protocol: obswebsocket.json\r\n\r\n"), token);
            using var socket = WebSocket.CreateFromStream(stream, isServer: true, subProtocol: "obswebsocket.json", keepAliveInterval: Timeout.InfiniteTimeSpan);
            const string salt = "fixture-salt", nonce = "fixture-challenge";
            await SendAsync(socket, new { op = 0, d = new { rpcVersion = 1, authentication = new { salt, challenge = nonce } } }, token);
            var identify = await ReceiveAsync(socket, 1, token);
            string Base64Hash(string value) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
            if (identify.GetProperty("authentication").GetString() != Base64Hash(Base64Hash(password + salt) + nonce))
                throw new InvalidOperationException("OBS authentication response did not match the challenge.");
            await SendAsync(socket, new { op = 2, d = new { negotiatedRpcVersion = 1 } }, token);
            await ReplyAsync(socket, "GetRecordStatus", new { outputActive = active }, token);
            if (connection == 1)
            {
                await ReplyAsync(socket, "StartRecord", new { }, token);
                active = true;
            }
            if (connection == 2)
                await ReplyAsync(socket, "StopRecord", new { outputPath = "Synthetic lesson.mkv" }, token);
        }
    }

    private static async Task ReplyAsync(WebSocket socket, string type, object data, CancellationToken token)
    {
        var request = await ReceiveAsync(socket, 6, token);
        if (request.GetProperty("requestType").GetString() != type)
            throw new InvalidOperationException($"OBS expected {type}.");
        await SendAsync(socket, new
        {
            op = 7,
            d = new { requestType = type, requestId = request.GetProperty("requestId").GetString(),
                requestStatus = new { result = true, code = 100 }, responseData = data }
        }, token);
    }

    private static ValueTask SendAsync(WebSocket socket, object data, CancellationToken token) =>
        socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(data).AsMemory(), WebSocketMessageType.Text, true, token);

    private static async Task<JsonElement> ReceiveAsync(WebSocket socket, int opcode, CancellationToken token)
    {
        var bytes = new byte[4096];
        var frame = await socket.ReceiveAsync(bytes.AsMemory(), token);
        if (!frame.EndOfMessage || frame.MessageType != WebSocketMessageType.Text)
            throw new InvalidOperationException("OBS test did not receive a text frame.");
        using var json = JsonDocument.Parse(bytes.AsMemory(0, frame.Count));
        if (json.RootElement.GetProperty("op").GetInt32() != opcode)
            throw new InvalidOperationException("OBS test received an unexpected request.");
        return json.RootElement.GetProperty("d").Clone();
    }
}
