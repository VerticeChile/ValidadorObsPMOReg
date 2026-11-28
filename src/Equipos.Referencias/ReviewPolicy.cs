using System.Text.Json;

sealed record ReviewPolicy(List<string> RuleOrder, Dictionary<string, string[]> MaterialFamilies, List<string> PendingLookupMaterials)
{
    public static ReviewPolicy Load(string path)
    {
        var policy = JsonSerializer.Deserialize<ReviewPolicy>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("La configuración de reglas está vacía.");
        if (policy.RuleOrder is null || policy.RuleOrder.Count == 0 || policy.RuleOrder.Any(string.IsNullOrWhiteSpace)
            || policy.RuleOrder.Distinct().Count() != policy.RuleOrder.Count || policy.MaterialFamilies is null || policy.PendingLookupMaterials is null
            || policy.MaterialFamilies.Any(pair => string.IsNullOrWhiteSpace(pair.Key) || pair.Value is null || pair.Value.Any(string.IsNullOrWhiteSpace))
            || policy.PendingLookupMaterials.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Configuración de reglas incompleta o inválida.");
        return policy;
    }
}
