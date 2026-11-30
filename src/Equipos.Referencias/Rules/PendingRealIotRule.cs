static class PendingRealIotRule
{
    public static Observation? Evaluate(RuleContext context)
    {
        return IsApplicable(context)
            ? new Observation("No se encontró el equipo en la planilla de referencia. Pendiente consulta en Real-IOT", ObservationKind.PendingRealIot)
            : null;
    }

    public static bool IsApplicable(RuleContext context) => ReviewFacts.ReferenceAvailable(context)
        && ReviewFacts.Quantity(context.Row, "cantidadTerreno") == 0
        && context.Policy?.PendingLookupMaterials.Any(material => TextRules.Normalize(material) == TextRules.Normalize(context.Row.Material)) == true
        && !EquipmentMatching.HasEvidence(context);
}
