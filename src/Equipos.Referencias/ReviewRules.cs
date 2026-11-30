static class ReviewRules
{
    public static IReadOnlyList<ReviewRule> Create(IReadOnlyList<string> order)
    {
        var registry = new Dictionary<string, ReviewRule>(StringComparer.Ordinal)
        {
            ["missingReference"] = MissingReferenceRule.Evaluate,
            ["commentIdentification"] = CommentIdentificationRule.Evaluate,
            ["quantityDifference"] = QuantityDifferenceRule.Evaluate,
            ["reportEquipment"] = EquipmentReportRule.Evaluate,
            ["realIot"] = RealIotRule.Evaluate,
            ["pendingRealIot"] = PendingRealIotRule.Evaluate,
            ["notFound"] = NotFoundRule.Evaluate
        };
        return order.Select(id => registry.TryGetValue(id, out var rule) ? rule
            : throw new InvalidDataException($"Regla no registrada: {id}.")).ToList();
    }

    public static Observation? Apply(RuleContext context, IEnumerable<ReviewRule> rules)
    {
        foreach (var rule in rules)
        {
            var observation = rule(context);
            if (observation is not null) return observation;
        }
        return null;
    }
}
