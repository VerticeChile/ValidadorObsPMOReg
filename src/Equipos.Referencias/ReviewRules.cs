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
        var direct = family.Where(e => TextRules.Normalize(e.Group) == groupKey && groupKey.Length > 0
            || e.Patios.Any(p => TextRules.Normalize(p) == groupKey && groupKey.Length > 0)
            || TextRules.Normalize(e.Name) == groupKey && groupKey.Length > 0).ToList();
        var tension = TextRules.Voltage(row.Group, row.Installation);
        var found = direct.Count > 0 ? direct
            : TextRules.Normalize(row.Material) == "BARRAS" && tension.Min.HasValue
                ? family.Where(e => e.Patios.Any(p => TextRules.ExplicitVoltages(p).Any(v => v >= tension.Min && v <= tension.Max))).ToList()
                : [];
        if (found.Count == 0) return null;
        var names = found.Select(e => string.IsNullOrWhiteSpace(e.Name) ? $"[sin Nombre_ACTIVOS, fila {e.Row}]" : e.Name.Trim());
        return new Observation($"Reportado en planilla {Path.GetFileName(reference.RelativePath)} {found.Count} equipos con tensión {tension.Label} ({string.Join(", ", names)})", ObservationKind.Match);
    }
}
