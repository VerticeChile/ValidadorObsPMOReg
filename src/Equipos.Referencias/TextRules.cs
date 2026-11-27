using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

static class TextRules
{
public static string Normalize(string? text)
{
    var s = (text ?? "").ToUpperInvariant().Normalize(NormalizationForm.FormD);
    return new string(s.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c)).ToArray());
}
public static List<double> ExplicitVoltages(string text) => Regex.Matches(text ?? "", @"(?<![\d.,])(\d+(?:[.,]\d+)?)\s*K\s*V\b", RegexOptions.IgnoreCase).Select(m => double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture)).ToList();
public static (double? Min, double? Max, string Label) Voltage(string group, string installation)
{
    var volts = ExplicitVoltages(group).Distinct().ToList();
    if (volts.Count == 1) return (volts[0], volts[0], volts[0].ToString("0.##", CultureInfo.InvariantCulture) + " kV");
    if (volts.Count > 1 || Regex.IsMatch(group, @"\d\s*/\s*\d+\s*K\s*V", RegexOptions.IgnoreCase)) return (null, null, "ambigua");
    var text = group.Trim();
    if (!text.StartsWith("PA ", StringComparison.OrdinalIgnoreCase)) return (null, null, "no determinada");
    var tail = text[3..].Trim();
    if (!tail.StartsWith(installation, StringComparison.OrdinalIgnoreCase)) return (null, null, "no determinada");
    tail = tail[installation.Length..].Trim();
    if (tail.Length == 0) return (null, null, "no determinada");
    return char.ToUpperInvariant(tail[0]) switch
    {
        'M' => (1000, 1000, "1000 kV"), 'U' => (750, 750, "750 kV"), 'K' => (500, 500, "500 kV"), 'L' => (345, 345, "345 kV"), 'J' => (220, 220, "220 kV"),
        'A' => (154, 154, "154 kV"), 'Q' => (121, 121, "121 kV"), 'H' => (100, 110, "100–110 kV"), 'B' => (66, 69, "66–69 kV"),
        'F' => (33, 44, "33–44 kV"), 'E' => (20, 23, "20–23 kV"), 'C' => (11, 15, "11–15 kV"), 'D' => (2.4, 6.6, "2,4–6,6 kV"),
        _ => (null, null, "no determinada")
    };
}
}
