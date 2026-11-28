using System.Globalization;

static class ReviewFacts
{
    public static bool ReferenceAvailable(RuleContext context) => context.Reference.FileExists && context.Reference.RelativePath is not null;

    public static decimal? Quantity(ReviewRow row, string field) => row.Fields.TryGetValue(field, out var value)
        && decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var quantity) && quantity >= 0 ? quantity : null;
}
