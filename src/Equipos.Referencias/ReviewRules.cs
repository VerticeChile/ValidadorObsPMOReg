static class ReviewRules
{
    // The first rule returning an observation wins; null passes control to the next rule.
    public static Observation? Apply(RuleContext context, IEnumerable<ReviewRule> rules)
    {
        foreach (var rule in rules)
        {
            var observation = rule(context);
            if (observation is not null) return observation;
        }
        return null;
    }

    public static Observation? ReportEquipment(RuleContext context)
    {
        var (row, reference) = context;
        if (reference.RelativePath is null)
            return new Observation("Sin planilla de referencia para la instalación", ObservationKind.MissingReference);
        if (!reference.FileExists)
            return new Observation($"Planilla de referencia no encontrada: {reference.RelativePath}", ObservationKind.MissingReference);

        var family = reference.Equipment.Where(e => TextRules.Normalize(e.Family) == TextRules.Normalize(row.Material)).ToList();
        var groupKey = TextRules.Normalize(row.Group);
        var tension = TextRules.Voltage(row.Group, row.Installation);
        var found = TextRules.Normalize(row.Material) == "BARRAS"
            ? tension.Min.HasValue
                ? family.Where(e => e.Patios.Any(p => TextRules.ExplicitVoltages(p).Any(v => v >= tension.Min && v <= tension.Max))).ToList()
                : []
            : family.Where(e => groupKey.Length > 0 && TextRules.Normalize(e.Group) == groupKey).ToList();
        if (found.Count == 0) return null;
        var groups = found.GroupBy(e => e.OperationDate).Select(group =>
        {
            var names = group.Select(e => string.IsNullOrWhiteSpace(e.Name) ? $"[sin Nombre_ACTIVOS, fila {e.Row}]" : e.Name.Trim());
            var date = group.Key.StartsWith("sin fecha", StringComparison.Ordinal) || group.Key.StartsWith("fecha", StringComparison.Ordinal)
                ? group.Key : "con entrada en operación " + group.Key;
            return $"{group.Count()} {(group.Count() == 1 ? "registro" : "registros")} {date} ({string.Join(", ", names)})";
        });
        return new Observation($"En {Path.GetFileName(reference.RelativePath)} existen {string.Join(", ", groups)}", ObservationKind.Match);
    }
}
