static class CommentIdentificationRule
{
    public static Observation? Evaluate(RuleContext context)
    {
        if (!ReviewFacts.ReferenceAvailable(context)) return null;
        var recovered = EquipmentMatching.Recovered(context);
        var eligible = EquipmentMatching.Eligible(context, recovered.Select(item => item.Equipment).ToList());
        var eligibleRows = eligible.Select(item => item.Row).ToHashSet(StringComparer.Ordinal);
        var identified = recovered.Where(item => eligibleRows.Contains(item.Equipment.Row)).Select(item => item.Equipment with
        {
            Name = (item.Id.Length > 0 ? $"ID indicado en comentario {item.Id}: " : "Sin ID en comentario: ") + item.Name
        }).ToList();
        if (identified.Count == 0) return null;
        var text = "Equipos sin nombre activo ni ID activo, y sin paño informado. Identificación recuperada del comentario. "
            + ObservationText.Report(context.Reference.RelativePath!, identified);
        var direct = EquipmentMatching.Eligible(context, EquipmentMatching.Direct(context));
        if (direct.Count > 0) text += ". También hay registros con paño informado: " + ObservationText.Report(context.Reference.RelativePath!, direct);
        return new Observation(text, ObservationKind.Match);
    }
}
