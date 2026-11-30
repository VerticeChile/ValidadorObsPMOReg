using System.Text.Json;

static class RealIotPages
{
    public static async Task<IReadOnlyList<JsonElement>> ReadAsync(IRealIotTools tools, string tool,
        IReadOnlyDictionary<string, object?> arguments, string? contextId, CancellationToken cancellationToken)
    {
        var items = new List<JsonElement>();
        int? total = null;
        for (var page = 1; page <= 10000; page++)
        {
            var args = new Dictionary<string, object?>(arguments) { ["limite"] = 100, ["pagina"] = page };
            if (contextId is not null) args["contexto_id"] = contextId;
            var result = await tools.CallAsync(tool, args, cancellationToken);
            if (contextId is not null && RealIotJson.Text(result, "CONT_ID") != contextId)
                throw new InvalidDataException("El MCP devolvió un contexto distinto del solicitado.");
            if (!int.TryParse(RealIotJson.Text(result, "total"), out var reportedTotal) || reportedTotal < 0
                || !int.TryParse(RealIotJson.Text(result, "pagina"), out var reportedPage) || reportedPage != page
                || (total.HasValue && total.Value != reportedTotal)
                || !result.TryGetProperty("datos", out var data) || data.ValueKind != JsonValueKind.Array
                || !result.TryGetProperty("hay_mas", out var more) || more.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException("La paginación del MCP está incompleta o cambió durante la lectura.");
            total = reportedTotal;
            if (data.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.Object))
                throw new InvalidDataException("El MCP devolvió registros con un formato incorrecto.");
            items.AddRange(data.EnumerateArray().Select(item => item.Clone()));
            if (!more.GetBoolean())
            {
                if (items.Count != total) throw new InvalidDataException("El total del MCP no coincide con las páginas recibidas.");
                return items;
            }
            if (data.GetArrayLength() == 0 || items.Count >= total)
                throw new InvalidDataException("El MCP informó páginas adicionales inconsistentes.");
        }
        throw new InvalidDataException("Se excedió el límite de páginas del MCP.");
    }

    public static async Task<string> SelectContextAsync(IRealIotTools tools, string name, CancellationToken cancellationToken)
    {
        var contexts = await ReadAsync(tools, "listar_contextos", new Dictionary<string, object?>(), null, cancellationToken);
        var found = contexts.Where(item => RealIotNames.Exact(RealIotJson.Text(item, "nombre")) == RealIotNames.Exact(name)).ToArray();
        if (found.Length != 1 || RealIotJson.Text(found[0], "contexto_id").Length == 0)
            throw new InvalidDataException($"El contexto '{name}' no está autorizado o no es único. Ejecuta 'mcp contextos' y revisa contextName.");
        return RealIotJson.Text(found[0], "contexto_id");
    }
}
