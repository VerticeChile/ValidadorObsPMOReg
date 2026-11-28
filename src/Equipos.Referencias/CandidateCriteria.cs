using System.Text.Json;
using System.Text.RegularExpressions;

sealed record FieldDefinition(string Column, int HeaderRow, string Header);
sealed record Criterion(string Field, string Operator, string? Value);
sealed record CandidateConfiguration(Dictionary<string, FieldDefinition> Fields, List<Criterion> Criteria)
{
    public static CandidateConfiguration Load(string path)
    {
        var configuration = JsonSerializer.Deserialize<CandidateConfiguration>(File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("La configuración de candidatos está vacía.");
        configuration.Validate();
        return configuration;
    }

    public void Validate()
    {
        if (Fields is null || Criteria is null) throw new InvalidDataException("La configuración requiere fields y criteria.");
        foreach (var (name, field) in Fields)
        {
            if (string.IsNullOrWhiteSpace(name) || field is null || field.HeaderRow < 1 || string.IsNullOrWhiteSpace(field.Header)
                || string.IsNullOrWhiteSpace(field.Column) || !Regex.IsMatch(field.Column, "^[A-Z]{1,3}$"))
                throw new InvalidDataException($"Definición de campo inválida: {name}.");
        }
        foreach (var criterion in Criteria)
        {
            if (criterion is null || string.IsNullOrWhiteSpace(criterion.Field) || !Fields.ContainsKey(criterion.Field))
                throw new InvalidDataException("Un criterio hace referencia a un campo inexistente.");
            if (criterion.Operator is not ("notEmpty" or "notEquals" or "equals"))
                throw new InvalidDataException($"Operador de criterio no admitido: {criterion.Operator}.");
            if (criterion.Operator is "notEquals" or "equals" && criterion.Value is null)
                throw new InvalidDataException($"El operador {criterion.Operator} requiere un valor.");
        }
    }
}

static class CandidateCriteria
{
    public static bool Matches(ReviewRow row, IReadOnlyList<Criterion> criteria) => criteria.All(criterion =>
    {
        if (!row.Fields.TryGetValue(criterion.Field, out var value))
            throw new InvalidDataException($"La fila {row.Number} no contiene el campo {criterion.Field}.");
        return criterion.Operator switch
        {
            "notEmpty" => !string.IsNullOrWhiteSpace(value),
            "notEquals" => TextRules.Normalize(value) != TextRules.Normalize(criterion.Value),
            "equals" => TextRules.Normalize(value) == TextRules.Normalize(criterion.Value),
            _ => throw new InvalidDataException($"Operador no admitido: {criterion.Operator}.")
        };
    });
}
