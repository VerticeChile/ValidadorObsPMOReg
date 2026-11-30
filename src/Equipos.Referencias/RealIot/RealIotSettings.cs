using System.Text.Json;

sealed record RealIotSettings(Uri Endpoint, string ContextName, Uri RedirectUri, string Scope,
    int MinimumIntervalMilliseconds, int MaximumRetries, List<string> WorkTypes,
    Dictionary<string, string[]> NameVariants, Dictionary<string, string> StateResponses, Dictionary<string, string[]> WorkTypePrefixes)
{
    public static RealIotSettings Load(string path)
    {
        var settings = JsonSerializer.Deserialize<RealIotSettings>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("La configuración de Real-IOT está vacía.");
        if (settings.Endpoint is null || !settings.Endpoint.IsAbsoluteUri || settings.Endpoint.Scheme != "https"
            || !string.IsNullOrEmpty(settings.Endpoint.UserInfo) || !string.IsNullOrEmpty(settings.Endpoint.Fragment)
            || string.IsNullOrWhiteSpace(settings.ContextName) || settings.RedirectUri is null
            || !settings.RedirectUri.IsAbsoluteUri || settings.RedirectUri.Scheme != "http" || settings.RedirectUri.Host != "127.0.0.1"
            || settings.RedirectUri.Port < 1024
            || !settings.RedirectUri.AbsolutePath.EndsWith('/') || settings.RedirectUri.Query.Length != 0
            || settings.RedirectUri.Fragment.Length != 0 || string.IsNullOrWhiteSpace(settings.Scope)
            || settings.MinimumIntervalMilliseconds < 1000 || settings.MaximumRetries is < 0 or > 5
            || settings.WorkTypes is null || settings.WorkTypes.Count == 0 || settings.WorkTypes.Any(string.IsNullOrWhiteSpace)
            || settings.WorkTypePrefixes is null || settings.WorkTypes.Any(name => !settings.WorkTypePrefixes.TryGetValue(name, out var prefixes)
                || prefixes is null || prefixes.Length == 0 || prefixes.Any(string.IsNullOrWhiteSpace))
            || settings.NameVariants is null || settings.NameVariants.Any(p => string.IsNullOrWhiteSpace(p.Key)
                || p.Value is null || p.Value.Any(string.IsNullOrWhiteSpace))
            || settings.StateResponses is null || settings.StateResponses.Count == 0
            || settings.StateResponses.Keys.Select(TextRules.Normalize).Distinct().Count() != settings.StateResponses.Count
            || settings.StateResponses.Any(p => string.IsNullOrWhiteSpace(p.Key) || string.IsNullOrWhiteSpace(p.Value)))
            throw new InvalidDataException("Configuración de Real-IOT inválida (HTTPS, retorno local, contexto, tipos y respuestas requeridos).");
        return settings;
    }
}
