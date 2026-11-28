static class EquipmentReportRule
{
    public static Observation? Evaluate(RuleContext context)
    {
        if (!ReviewFacts.ReferenceAvailable(context)) return null;
        var equipment = EquipmentMatching.Eligible(context, EquipmentMatching.Direct(context));
        return equipment.Count == 0 ? null : new Observation(ObservationText.Report(context.Reference.RelativePath!, equipment), ObservationKind.Match);
    }
}
