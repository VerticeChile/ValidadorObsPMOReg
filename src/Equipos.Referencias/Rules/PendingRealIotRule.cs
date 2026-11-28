static class PendingRealIotRule
{
    public static Observation? Evaluate(RuleContext context)
    {
        if (!ReviewFacts.ReferenceAvailable(context) || ReviewFacts.Quantity(context.Row, "cantidadTerreno") != 0
            || context.Policy?.PendingLookupMaterials.Any(material => TextRules.Normalize(material) == TextRules.Normalize(context.Row.Material)) != true
            || EquipmentMatching.HasEvidence(context)) return null;
        return new Observation("No se encontró el equipo en la planilla de referencia. Pendiente de consulta en Real-IOT para determinar el motivo.", ObservationKind.Diagnostic);
    }
}
