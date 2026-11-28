static class NotFoundRule
{
    public static Observation? Evaluate(RuleContext context)
    {
        if (!ReviewFacts.ReferenceAvailable(context) || ReviewFacts.Quantity(context.Row, "cantidadTerreno") != 0
            || !EquipmentMatching.CanSearch(context) || EquipmentMatching.HasEvidence(context)) return null;
        return new Observation("No existe en el levantamiento realizado ni en nuestros registros. Confirmar Zona", ObservationKind.Diagnostic);
    }
}
