using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KarimEldamatyWindows;

internal static class ObsLoopbackCheck
{
    internal static async Task RunAsync()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = deadline.Token;
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        int port = ((IPEndPoint)server.LocalEndpoint).Port;
        var response = RespondAsync(server, token);
        var client = ObsRecording.SendAsync(port, "velin-test-secret", ObsRecordingCommand.Start, token);
        await Task.WhenAll(response, client);
        Require(await client == "OBS started recording.", "Start confirmation");
    }

    private static async Task RespondAsync(TcpListener server, CancellationToken token)
    {
        using var peer = await server.AcceptTcpClientAsync(token);
        using var stream = peer.GetStream();
        using var headers = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        string? key = null, header;
        while (!string.IsNullOrEmpty(header = await headers.ReadLineAsync(token)))
            if (header.StartsWith("Sec-WebSocket-Key: ", StringComparison.OrdinalIgnoreCase))
                key = header["Sec-WebSocket-Key: ".Length..];
        Require(key != null, "WebSocket upgrade");
        var accepted = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        await stream.WriteAsync(Encoding.ASCII.GetBytes(
            $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accepted}\r\n\r\n"), token);
        using var socket = WebSocket.CreateFromStream(stream, isServer: true, subProtocol: null, keepAliveInterval: TimeSpan.Zero);

        await SendAsync(socket, 0, new
        {
            rpcVersion = 1, authentication = new { salt = "obs-test-salt", challenge = "obs-test-challenge" }
        }, token);
        var identify = await ReceiveAsync(socket, 1, token);
        Require(identify.GetProperty("authentication").GetString() == "n6mOwfPQtK1ofZPYerb1eOeZV72R1qzIs6BXC0x9/1o=", "Authenticated Identify");
        await SendAsync(socket, 2, new { negotiatedRpcVersion = 1 }, token);
        await ReplyAsync("GetRecordStatus", new { outputActive = false });
        await ReplyAsync("StartRecord", new { });

        async Task ReplyAsync(string requestType, object data)
        {
            var request = await ReceiveAsync(socket, 6, token);
            Require(request.GetProperty("requestType").GetString() == requestType, requestType);
            await SendAsync(socket, 7, new
            {
                requestType, requestId = request.GetProperty("requestId").GetString(),
                requestStatus = new { result = true, code = 100 }, responseData = data
            }, token);
        }
    }

    private static async Task SendAsync(WebSocket socket, int op, object data, CancellationToken token)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new { op, d = data });
        await socket.SendAsync(json.AsMemory(), WebSocketMessageType.Text, true, token);
    }

    private static async Task<JsonElement> ReceiveAsync(WebSocket socket, int op, CancellationToken token)
    {
        var buffer = new byte[4096];
        var result = await socket.ReceiveAsync(buffer.AsMemory(), token);
        Require(result.EndOfMessage && result.MessageType == WebSocketMessageType.Text, "Complete JSON message");
        using var json = JsonDocument.Parse(buffer.AsMemory(0, result.Count));
        Require(json.RootElement.GetProperty("op").GetInt32() == op, $"Operation {op}");
        return json.RootElement.GetProperty("d").Clone();
    }

    private static void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidDataException("OBS loopback fixture: " + name);
    }
}
