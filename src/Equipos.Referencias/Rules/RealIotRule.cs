static class RealIotRule
{
    public static Observation? Evaluate(RuleContext context)
    {
        if (!PendingRealIotRule.IsApplicable(context) || context.RealIot is null || context.RealIotResponses is null) return null;
        var decision = RealIotDecisionRules.Decide(context.RealIot, context.RealIotResponses);
        return decision.Text is null ? null : new Observation(decision.Text,
            decision.Text.Length == 0 ? ObservationKind.Suppressed : ObservationKind.Diagnostic);
    }
}
