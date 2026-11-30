using System.Diagnostics;
using System.Net;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

sealed class RealIotAuthenticationException(string message, Exception? innerException = null) : Exception(message, innerException);
sealed class RealIotQueryException(string message) : Exception(message);

sealed class RealIotMcpConnection(McpClient client, RealIotSettings settings) : IRealIotTools, IAsyncDisposable
{
    private static readonly HashSet<string> AllowedTools = ["listar_contextos", "consultar_catalogos", "buscar_equipos", "buscar_trabajos", "obtener_trabajo"];
    private readonly SemaphoreSlim gate = new(1, 1);
    private long lastCall;

    public static async Task<RealIotMcpConnection> ConnectAsync(RealIotSettings settings, bool interactive, CancellationToken cancellationToken)
    {
        var cache = new McpTokenCache(SecretStore.Create(settings));
        if (!interactive && await cache.GetTokensAsync(cancellationToken) is null)
            throw new RealIotAuthenticationException("Real-IOT no está autorizado para esta aplicación. Ejecuta primero 'mcp login'.");
        var buffered = new BufferedRequestHandler(new HttpClientHandler());
        var compatibility = new OAuthCompatibilityHandler(settings.Endpoint, buffered);
        var http = new HttpClient(compatibility)
            { Timeout = TimeSpan.FromMinutes(interactive ? 7 : 1) };
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = settings.Endpoint, TransportMode = HttpTransportMode.StreamableHttp, EnableStandaloneGetStream = false,
            ConnectionTimeout = TimeSpan.FromMinutes(interactive ? 6 : 1),
            OAuth = new ClientOAuthOptions
            {
                RedirectUri = settings.RedirectUri, Scopes = settings.Scope.Split(' ', StringSplitOptions.RemoveEmptyEntries), TokenCache = cache,
                ScopeSelector = _ => settings.Scope.Split(' ', StringSplitOptions.RemoveEmptyEntries),
                DynamicClientRegistration = new() { ClientName = "Equipos Referencias", ApplicationType = "native" },
                AuthorizationCallbackHandler = interactive ? (context, token) => BrowserAuthorization.AuthorizeAsync(compatibility.RestoreAuthorizationQuery(context), token)
                    : (_, _) => throw new RealIotAuthenticationException("La sesión necesita autorización. Ejecuta 'mcp login'.")
            }
        }, http, ownsHttpClient: true);
        try
        {
            var client = await McpClient.CreateAsync(transport, new McpClientOptions
            { ClientInfo = new Implementation { Name = "Equipos.Referencias", Version = "1.0.0" } }, cancellationToken: cancellationToken);
            try
            {
                var names = (await client.ListToolsAsync(cancellationToken: cancellationToken)).Select(t => t.Name).ToHashSet();
                if (!AllowedTools.IsSubsetOf(names)) throw new RealIotQueryException("El servidor MCP no ofrece todas las herramientas de lectura requeridas.");
                return new(client, settings);
            }
            catch { await client.DisposeAsync(); throw; }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { await transport.DisposeAsync(); throw; }
        catch (Exception ex) when (ex is not RealIotAuthenticationException && ex is not RealIotQueryException)
        {
            await transport.DisposeAsync();
            throw new RealIotAuthenticationException(ConnectionError(ex, buffered), ex);
        }
        catch { await transport.DisposeAsync(); throw; }
    }

    internal static string ConnectionError(Exception exception, BufferedRequestHandler request)
    {
        var errors = new List<Exception>();
        for (var error = exception; error is not null; error = error.InnerException) errors.Add(error);
        var authorization = errors.OfType<RealIotAuthenticationException>().FirstOrDefault();
        if (authorization is not null) return authorization.Message;
        var reason = errors.Any(e => e is TimeoutException or OperationCanceledException) ? "Tiempo de espera agotado"
            : request.LastStatus is { } status && (int)status >= 400 ? $"El servidor respondió HTTP {(int)status}"
            : "Fallo de conexión: " + string.Join(" → ", errors.Select(e => e.GetType().Name));
        // Sólo tipos, estado HTTP y ruta sin query: nunca mensajes OAuth, cuerpos ni tokens.
        return $"No se pudo conectar o autorizar Real-IOT. {reason}" + (request.LastRequest is null ? "." : $" en {request.LastRequest}.");
    }

    public async Task<JsonElement> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken)
    {
        if (!AllowedTools.Contains(tool)) throw new InvalidOperationException("La herramienta no está permitida en esta conexión de sólo lectura.");
        await gate.WaitAsync(cancellationToken);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                var elapsed = lastCall == 0 ? double.PositiveInfinity : Stopwatch.GetElapsedTime(lastCall).TotalMilliseconds;
                if (elapsed < settings.MinimumIntervalMilliseconds)
                    await Task.Delay(TimeSpan.FromMilliseconds(settings.MinimumIntervalMilliseconds - elapsed), cancellationToken);
                lastCall = Stopwatch.GetTimestamp();
                try
                {
                    var result = await client.CallToolAsync(tool, arguments, cancellationToken: cancellationToken);
                    if (result.IsError == true)
                    {
                        var content = string.Join("\n", result.Content.OfType<TextContentBlock>().Select(c => c.Text));
                        if (content.Contains("rate_limit_exceeded", StringComparison.OrdinalIgnoreCase)
                            && attempt < settings.MaximumRetries)
                        { await BackoffAsync(attempt, cancellationToken); continue; }
                        throw new RealIotQueryException("El MCP devolvió un error en " + tool + "; no acredita ausencia de datos.");
                    }
                    if (result.StructuredContent is { } structured) return structured.Clone();
                    var text = result.Content.OfType<TextContentBlock>().SingleOrDefault()?.Text;
                    if (text is null) throw new RealIotQueryException("El MCP no devolvió JSON en " + tool + ".");
                    using var document = JsonDocument.Parse(text);
                    if (document.RootElement.TryGetProperty("error", out _))
                        throw new RealIotQueryException("El MCP devolvió un error de consulta en " + tool + ".");
                    return document.RootElement.Clone();
                }
                catch (Exception ex) when (FindHttpStatus(ex) is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable
                    && attempt < settings.MaximumRetries)
                { await BackoffAsync(attempt, cancellationToken); }
                catch (OperationCanceledException) { throw; }
                catch (RealIotAuthenticationException) { throw; }
                catch (Exception ex) when (HasAuthenticationFailure(ex))
                { throw new RealIotAuthenticationException("La sesión necesita autorización. Ejecuta 'mcp login'."); }
                catch (Exception ex) when (ex is McpException or HttpRequestException or JsonException or InvalidOperationException)
                { throw new RealIotQueryException("Falló la consulta MCP " + tool + "; no acredita ausencia de datos."); }
            }
        }
        finally { gate.Release(); }
    }

    private static HttpStatusCode? FindHttpStatus(Exception ex) => ex is HttpRequestException http ? http.StatusCode
        : ex.InnerException is not null ? FindHttpStatus(ex.InnerException) : null;
    private static bool HasAuthenticationFailure(Exception ex) => ex is RealIotAuthenticationException
        || ex.InnerException is not null && HasAuthenticationFailure(ex.InnerException);
    private static Task BackoffAsync(int attempt, CancellationToken cancellationToken) => Task.Delay(TimeSpan.FromSeconds(5 * (attempt + 1)), cancellationToken);
    public async ValueTask DisposeAsync() { await client.DisposeAsync(); gate.Dispose(); }
}
