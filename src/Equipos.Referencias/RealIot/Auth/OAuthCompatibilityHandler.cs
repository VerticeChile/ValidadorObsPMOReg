using System.Text;
using System.Text.Json.Nodes;
using System.Web;
using ModelContextProtocol.Authentication;

// El SDK 2.4 solicita client_secret_post incluso cuando el servidor sólo anuncia
// clientes públicos. Se adapta exclusivamente el registro nativo descubierto;
// el SDK sigue realizando y validando OAuth, PKCE, state y la renovación.
sealed class OAuthCompatibilityHandler(Uri endpoint, HttpMessageHandler inner) : DelegatingHandler(inner)
{
    private Uri? registrationEndpoint;
    private Uri? authorizationEndpoint;

    public AuthorizationCallbackContext RestoreAuthorizationQuery(AuthorizationCallbackContext context)
    {
        // El SDK 2.4 reemplaza la query del endpoint al agregar los parámetros OAuth.
        // Se recuperan los parámetros publicados, sin fijar rutas del servidor.
        if (authorizationEndpoint is null || authorizationEndpoint.Query.Length == 0) return context;
        if (Uri.Compare(context.AuthorizationUri, authorizationEndpoint, UriComponents.SchemeAndServer | UriComponents.Path,
            UriFormat.UriEscaped, StringComparison.Ordinal) != 0)
            throw new RealIotAuthenticationException("La URL de autorización no corresponde al endpoint publicado.");
        var query = HttpUtility.ParseQueryString(authorizationEndpoint.Query);
        var generated = HttpUtility.ParseQueryString(context.AuthorizationUri.Query);
        foreach (var key in generated.AllKeys) query[key] = generated[key];
        return new AuthorizationCallbackContext
        {
            AuthorizationUri = new UriBuilder(context.AuthorizationUri) { Query = query.ToString() }.Uri,
            RedirectUri = context.RedirectUri
        };
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Post && request.RequestUri == registrationEndpoint && request.Content is not null)
        {
            var body = JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken));
            if (body is JsonObject fields && fields["application_type"]?.GetValue<string>() == "native"
                && fields["token_endpoint_auth_method"]?.GetValue<string>() == "client_secret_post"
                && fields["redirect_uris"] is JsonArray)
            {
                fields["token_endpoint_auth_method"] = "none";
                var original = request.Content;
                request.Content = new StringContent(fields.ToJsonString(), Encoding.UTF8, "application/json");
                original.Dispose();
            }
        }
        var response = await base.SendAsync(request, cancellationToken);
        if (request.Method == HttpMethod.Get && request.RequestUri is { } uri && SameOrigin(uri, endpoint)
            && (uri.AbsolutePath == "/.well-known/oauth-authorization-server" || uri.AbsolutePath == "/.well-known/openid-configuration")
            && response.IsSuccessStatusCode)
        {
            var metadata = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (Uri.TryCreate(metadata?["authorization_endpoint"]?.GetValue<string>(), UriKind.Absolute, out var authorization)
                && SameOrigin(authorization, endpoint)) authorizationEndpoint = authorization;
            if (metadata?["token_endpoint_auth_methods_supported"] is JsonArray methods && methods.Count == 1
                && methods[0]?.GetValue<string>() == "none"
                && Uri.TryCreate(metadata["registration_endpoint"]?.GetValue<string>(), UriKind.Absolute, out var registration)
                && SameOrigin(registration, endpoint)) registrationEndpoint = registration;
        }
        return response;
    }

    private static bool SameOrigin(Uri uri, Uri other) => uri.Scheme == "https" && uri.Scheme == other.Scheme
        && uri.Authority == other.Authority;
}
