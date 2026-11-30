using System.Text;
using System.Text.Json.Nodes;

// El SDK 2.4 solicita client_secret_post incluso cuando el servidor sólo anuncia
// clientes públicos. Se adapta exclusivamente el registro nativo descubierto;
// el SDK sigue realizando y validando OAuth, PKCE, state y la renovación.
sealed class PublicClientRegistrationHandler(Uri endpoint, HttpMessageHandler inner) : DelegatingHandler(inner)
{
    private Uri? registrationEndpoint;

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
