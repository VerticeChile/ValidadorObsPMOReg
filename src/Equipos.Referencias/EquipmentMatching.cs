static class EquipmentMatching
{
    public static bool SameFamily(Equipment equipment, RuleContext context)
    {
        var material = TextRules.Normalize(context.Row.Material);
        var family = TextRules.Normalize(equipment.Family);
        if (family == material) return true;
        return context.Policy?.MaterialFamilies.Any(pair => TextRules.Normalize(pair.Key) == material
            && pair.Value.Any(alias => TextRules.Normalize(alias) == family)) == true;
    }

    public static IReadOnlyList<Equipment> Direct(RuleContext context)
    {
        var family = context.Reference.Equipment.Where(e => SameFamily(e, context));
        var group = TextRules.Normalize(context.Row.Group);
        if (TextRules.Normalize(context.Row.Material) != "BARRAS")
            return family.Where(e => group.Length > 0 && TextRules.Normalize(e.Group) == group).ToList();
        var tension = TextRules.Voltage(context.Row.Group, context.Row.Installation);
        return tension.Min.HasValue
            ? family.Where(e => e.Patios.Any(p => TextRules.ExplicitVoltages(p).Any(v => v >= tension.Min && v <= tension.Max))).ToList()
            : [];
    }

    public static IReadOnlyList<RecoveredEquipment> Recovered(RuleContext context) => context.Reference.Equipment
        .Where(e => SameFamily(e, context)).Select(e => CommentIdentification.Recover(e, context.Row))
        .OfType<RecoveredEquipment>().ToList();

    public static IReadOnlyList<Equipment> Eligible(RuleContext context, IReadOnlyList<Equipment> equipment) =>
        EquipmentFilters.ByOperationDate(equipment, context.LastOperationDate);

    public static bool HasEvidence(RuleContext context) => Direct(context).Count > 0 || Recovered(context).Count > 0;

    public static bool CanSearch(RuleContext context) => TextRules.Normalize(context.Row.Group).StartsWith("PA" + TextRules.Normalize(context.Row.Installation), StringComparison.Ordinal)
        || TextRules.Normalize(context.Row.Material) == "BARRAS" && TextRules.Voltage(context.Row.Group, context.Row.Installation).Min.HasValue;
}
