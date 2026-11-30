using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

static class RealIotNames
{
    public static string Fold(string name) => new(name.ToUpperInvariant().Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
    public static string Exact(string name) => Regex.Replace(Fold(name).Trim(), @"\s+", " ");
    public static string Compact(string name) => Regex.Replace(Fold(name), @"\s+", "");

    public static IReadOnlyList<string> Variants(string name, IReadOnlyDictionary<string, string[]> replacements)
    {
        var variants = new List<string> { name };
        foreach (var (prefix, alternatives) in replacements)
            if (Exact(name).StartsWith(Exact(prefix) + " ", StringComparison.Ordinal))
                variants.AddRange(alternatives.Select(value => value + " " + Exact(name)[(Exact(prefix).Length + 1)..]));
        return variants.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static bool InstallationMatches(RealIotEquipment equipment, string installation)
    {
        var site = Exact(installation);
        var hierarchy = Exact(equipment.Hierarchy);
        var parts = hierarchy.Split("/S/E ", StringSplitOptions.None).Skip(1).Select(p => "S/E " + p.Split('/')[0]);
        var sites = parts.ToArray();
        if (sites.Length > 0) return sites.Contains(site, StringComparer.Ordinal);
        // Los registros retirados pueden conservar su nombre estando en Bodega.
        var name = Exact(equipment.Name);
        return Regex.IsMatch(name, @"(?<![A-Z0-9])" + Regex.Escape(site) + @"(?=$|\s+\d|\s+[ABCEH]T\d)");
    }
}
