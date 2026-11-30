using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Client;

static class McpOAuthTests
{
    public static async Task RunAsync()
    {
        var server = new OAuthFixture();
        var secret = new RealIotTests.MemorySecret();
        var cache = new McpTokenCache(secret);
        var compatibility = new OAuthCompatibilityHandler(new Uri(OAuthFixture.Origin + "/mcp"), new BufferedRequestHandler(server));
        using var http = new HttpClient(compatibility, false);
        await using (var client = await ConnectAsync(http, cache, (context, token) => server.Authorize(compatibility.RestoreAuthorizationQuery(context), token))) await client.ListToolsAsync();
        Check(server.Registrations == 1 && server.Authorizations == 1 && server.PkceValidated, "No se completó DCR/OAuth/PKCE.");
        var tokens = await cache.GetTokensAsync(default) ?? throw new Exception("No se guardaron los tokens.");
        Check(tokens.ClientId == "fixture-client" && tokens.RefreshToken == "fixture-refresh", "No se persistió el registro.");
        tokens.ExpiresIn = 0; tokens.ObtainedAt = DateTimeOffset.UtcNow.AddHours(-1);
        await cache.StoreTokensAsync(tokens, default);
        await using (var client = await ConnectAsync(http, new McpTokenCache(secret), (_, _) => throw new Exception("No debe abrir navegador al renovar."))) await client.ListToolsAsync();
        Check(server.Refreshes == 1 && server.Registrations == 1 && server.Authorizations == 1, "Un reinicio registró otro cliente o no renovó en silencio.");
        var badCache = new McpTokenCache(new RealIotTests.MemorySecret());
        var rejected = false;
        try { await using var client = await ConnectAsync(http, badCache, (_, _) => Task.FromResult<AuthorizationResult?>(new AuthorizationResult { Code = "fixture-code", State = "incorrecto", Iss = OAuthFixture.Origin })); }
        catch (Exception) { rejected = true; }
        Check(rejected && await badCache.GetTokensAsync(default) is null, "Se aceptó un callback con state incorrecto.");
        var confidentialServer = new OAuthFixture(publicOnly: false, queryEndpoints: false);
        var confidentialCompatibility = new OAuthCompatibilityHandler(new Uri(OAuthFixture.Origin + "/mcp"), new BufferedRequestHandler(confidentialServer));
        using var confidentialHttp = new HttpClient(confidentialCompatibility);
        await using (var client = await ConnectAsync(confidentialHttp, new McpTokenCache(new RealIotTests.MemorySecret()), (context, token) => confidentialServer.Authorize(confidentialCompatibility.RestoreAuthorizationQuery(context), token)))
            await client.ListToolsAsync();
        Check(confidentialServer.Registrations == 1, "No se preservó el método anunciado por otro servidor.");
        using var diagnostic = new BufferedRequestHandler(new HttpClientHandler());
        var safeError = RealIotMcpConnection.ConnectionError(new TimeoutException("access_token=secreto"), diagnostic);
        Check(safeError.Contains("Tiempo de espera") && !safeError.Contains("secreto"), "El diagnóstico filtra secretos o no distingue timeout.");
        Console.WriteLine("Pruebas SDK MCP: registro inicial, PKCE, rechazo de state, persistencia y renovación tras reinicio: correctas.");
    }

    private static async Task<McpClient> ConnectAsync(HttpClient http, ITokenCache cache, Func<AuthorizationCallbackContext, CancellationToken, Task<AuthorizationResult?>> callback)
    {
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(OAuthFixture.Origin + "/mcp"), TransportMode = HttpTransportMode.StreamableHttp, EnableStandaloneGetStream = false,
            OAuth = new ClientOAuthOptions { RedirectUri = new Uri("http://127.0.0.1:52847/callback/"), TokenCache = cache,
                Scopes = ["scada.read"], ScopeSelector = _ => ["scada.read"], AuthorizationCallbackHandler = callback,
                DynamicClientRegistration = new() { ClientName = "Equipos Referencias", ApplicationType = "native" } }
        }, http, ownsHttpClient: false);
        try { return await McpClient.CreateAsync(transport); }
        catch { await transport.DisposeAsync(); throw; }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }

    private sealed class OAuthFixture(bool publicOnly = true, bool queryEndpoints = true) : HttpMessageHandler
    {
        public const string Origin = "https://real-iot.fixture";
        public int Registrations, Refreshes, Authorizations;
        public bool PkceValidated;
        private string challenge = "";
        private int tokensIssued;
        public Task<AuthorizationResult?> Authorize(AuthorizationCallbackContext context, CancellationToken token)
        {
            Authorizations++;
            var query = HttpUtility.ParseQueryString(context.AuthorizationUri.Query);
            Check(queryEndpoints
                ? context.AuthorizationUri.AbsolutePath == "/oauth.php" && query.GetValues("route") is ["authorize"] && query["tenant"] == "fixture+scope"
                : context.AuthorizationUri.AbsolutePath == "/authorize" && query["route"] is null,
                "Se alteraron los parámetros publicados del endpoint de autorización.");
            Check(query.GetValues("state")?.Length == 1 && query["redirect_uri"] == context.RedirectUri.AbsoluteUri, "Se alteró state o callback al restaurar la URL.");
            challenge = query["code_challenge"]!;
            Check(query["scope"] == "scada.read" && query["code_challenge_method"] == "S256", "Scope o PKCE incorrectos.");
            return Task.FromResult<AuthorizationResult?>(new AuthorizationResult { Code = "fixture-code", State = query["state"], Iss = Origin });
        }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (request.Content is not null)
                Check(request.Content.Headers.ContentLength.HasValue && request.Headers.TransferEncodingChunked != true,
                    "El envío a IIS requiere Content-Length y no debe usar chunked.");
            var path = request.RequestUri!.AbsolutePath;
            var route = HttpUtility.ParseQueryString(request.RequestUri.Query)["route"];
            if (path == "/resource") return Json(new { resource = Origin + "/mcp", authorization_servers = new[] { Origin }, scopes_supported = new[] { "scada.read" } });
            if (path == "/.well-known/oauth-authorization-server") return Json(new { issuer = Origin, authorization_endpoint = Origin + (queryEndpoints ? "/oauth.php?route=authorize&tenant=fixture%2Bscope&state=published-state" : "/authorize"), token_endpoint = Origin + (queryEndpoints ? "/oauth.php?route=token" : "/token"), registration_endpoint = Origin + (queryEndpoints ? "/oauth.php?route=register" : "/register"), response_types_supported = new[] { "code" }, grant_types_supported = new[] { "authorization_code", "refresh_token" }, token_endpoint_auth_methods_supported = new[] { publicOnly ? "none" : "client_secret_post" }, code_challenge_methods_supported = new[] { "S256" }, scopes_supported = new[] { "scada.read" } });
            if (path == "/register" || path == "/oauth.php" && route == "register")
            {
                Registrations++;
                using var registration = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
                Check(registration.RootElement.GetProperty("token_endpoint_auth_method").GetString() == (publicOnly ? "none" : "client_secret_post"),
                    "El registro no respeta los métodos anunciados por el servidor.");
                Check(registration.RootElement.GetProperty("redirect_uris")[0].GetString() == "http://127.0.0.1:52847/callback/", "Callback distinto al registrado.");
                return Json(new { client_id = "fixture-client", token_endpoint_auth_method = "none", redirect_uris = new[] { "http://127.0.0.1:52847/callback/" } });
            }
            if (path == "/token" || path == "/oauth.php" && route == "token")
            {
                var fields = HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(token));
                Check(fields["client_id"] == "fixture-client", "Se perdió el client_id registrado.");
                if (fields["grant_type"] == "refresh_token") { Refreshes++; Check(fields["refresh_token"] == "fixture-refresh", "Refresh token incorrecto."); }
                else
                {
                    var hash = SHA256.HashData(Encoding.ASCII.GetBytes(fields["code_verifier"]!));
                    PkceValidated = Convert.ToBase64String(hash).TrimEnd('=').Replace('+', '-').Replace('/', '_') == challenge;
                    Check(PkceValidated && fields["code"] == "fixture-code", "No se verificó PKCE.");
                }
                tokensIssued++;
                return Json(new { access_token = "fixture-access-" + tokensIssued, token_type = "Bearer", refresh_token = "fixture-refresh", expires_in = 3600, scope = "scada.read" });
            }
            if (path == "/mcp")
            {
                if (request.Headers.Authorization?.Parameter != "fixture-access-" + tokensIssued || tokensIssued == 0)
                {
                    var response = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                    response.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue("Bearer", $"resource_metadata=\"{Origin}/resource\", scope=\"scada.read\""));
                    return response;
                }
                if (request.Method != HttpMethod.Post) return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
                using var rpc = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
                if (!rpc.RootElement.TryGetProperty("id", out var id)) return new HttpResponseMessage(HttpStatusCode.Accepted);
                if (rpc.RootElement.GetProperty("method").GetString() == "server/discover")
                    return Json(new { jsonrpc = "2.0", id, error = new { code = -32601, message = "Method not found" } });
                object result = rpc.RootElement.GetProperty("method").GetString() switch
                {
                    "initialize" => new { protocolVersion = "2025-03-26", capabilities = new { tools = new { } }, serverInfo = new { name = "Fixture Real-IOT", version = "1.0" } },
                    "tools/list" => new { tools = Array.Empty<object>() }, _ => new { }
                };
                return Json(new { jsonrpc = "2.0", id, result });
            }
            throw new Exception("Ruta OAuth/MCP inesperada: " + path);
        }
        private static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
    }
}
