static class QuantityDifferenceRule
{
    public static Observation? Evaluate(RuleContext context)
    {
        if (!ReviewFacts.ReferenceAvailable(context)
            || !context.Row.Fields.TryGetValue("observacionAntumanque", out var observation)
            || TextRules.Normalize(observation) != "SOBRAEQUIPOENTERRENO") return null;
        var original = ReviewFacts.Quantity(context.Row, "cantidad7T");
        var terrain = ReviewFacts.Quantity(context.Row, "cantidadTerreno");
        if (original is null || terrain is null || terrain <= original) return null;
        var equipment = EquipmentMatching.Eligible(context, EquipmentMatching.Direct(context));
        if (equipment.Count == 0 || equipment.Count != terrain) return null;
        return new Observation(ObservationText.Report(context.Reference.RelativePath!, equipment)
            + ", CONFIRMAR CON TERRENO SI HAY ALGUNA ELIMINACIÓN", ObservationKind.Match);
    }
}
