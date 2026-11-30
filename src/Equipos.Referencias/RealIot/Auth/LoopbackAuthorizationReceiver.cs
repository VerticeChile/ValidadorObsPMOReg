using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Web;
using ModelContextProtocol.Authentication;

// Socket local: evita depender de reservas URL de HTTP.sys o privilegios de administrador en Windows.
sealed class LoopbackAuthorizationReceiver : IDisposable
{
    private readonly TcpListener listener;
    public Uri Address { get; }
    public LoopbackAuthorizationReceiver(Uri address)
    {
        listener = new TcpListener(IPAddress.Loopback, address.Port);
        try { listener.Start(16); }
        catch (SocketException) { listener.Stop(); throw new RealIotAuthenticationException("No se pudo abrir el retorno local. Revisa el puerto de redirectUri en real-iot.json."); }
        Address = new UriBuilder(address) { Port = ((IPEndPoint)listener.LocalEndpoint).Port }.Uri;
    }

    public async Task<AuthorizationResult> WaitAsync(string expectedState, CancellationToken cancellationToken)
    {
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(cancellationToken);
            using var stream = client.GetStream();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                var request = await ReadRequestAsync(stream, timeout.Token);
                var firstLine = request.Split("\r\n", 2)[0].Split(' ');
                if (firstLine.Length != 3 || firstLine[0] != "GET" || !firstLine[1].StartsWith('/')
                    || firstLine[1].StartsWith("//") || !Uri.TryCreate(Address, firstLine[1], out var uri)
                    || uri.AbsolutePath != Address.AbsolutePath)
                { await ReplyAsync(stream, false, timeout.Token); continue; }
                var query = HttpUtility.ParseQueryString(uri.Query);
                if (query.GetValues("state") is not { Length: 1 } || query["state"] != expectedState)
                { await ReplyAsync(stream, false, timeout.Token); continue; }
                var error = query["error"];
                if (error is null && (query.GetValues("code") is not { Length: 1 } || string.IsNullOrWhiteSpace(query["code"])))
                { await ReplyAsync(stream, false, timeout.Token); continue; }
                await ReplyAsync(stream, true, timeout.Token);
                if (error is not null) throw new RealIotAuthenticationException("La autorización fue rechazada. Ejecuta 'mcp login' para reintentar.");
                return new AuthorizationResult { Code = query["code"], State = query["state"], Iss = query["iss"] };
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
            catch (IOException) { /* Un cliente que cierra el socket no cancela la autorización pendiente. */ }
        }
    }

    private static async Task<string> ReadRequestAsync(NetworkStream stream, CancellationToken token)
    {
        var buffer = new byte[8192];
        var count = 0;
        while (count < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(count), token);
            if (read == 0) throw new IOException("Solicitud local incompleta.");
            count += read;
            if (buffer.AsSpan(0, count).IndexOf("\r\n\r\n"u8) >= 0) return Encoding.ASCII.GetString(buffer, 0, count);
        }
        return "";
    }

    private static async Task ReplyAsync(NetworkStream stream, bool valid, CancellationToken token)
    {
        var body = Encoding.UTF8.GetBytes(valid ? "Autorización recibida. Puedes volver a la terminal." : "Retorno de autorización no válido.");
        var headers = Encoding.ASCII.GetBytes($"HTTP/1.1 {(valid ? "200 OK" : "400 Bad Request")}\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(headers, token);
        await stream.WriteAsync(body, token);
    }
    public void Dispose() => listener.Stop();
}
