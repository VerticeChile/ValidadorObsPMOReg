using System.Text;
using System.Globalization;
using System.Text.RegularExpressions;

record RecoveredEquipment(Equipment Equipment, string Id, string Name);

static class CommentIdentification
{
    public static RecoveredEquipment? Recover(Equipment equipment, ReviewRow row)
    {
        if (!string.IsNullOrWhiteSpace(equipment.ActiveId) || !string.IsNullOrWhiteSpace(equipment.Name)
            || !string.IsNullOrWhiteSpace(equipment.Group) || string.IsNullOrWhiteSpace(equipment.Comment)) return null;
        var group = TextRules.Normalize(row.Group);
        var installation = TextRules.Normalize(row.Installation);
        if (installation.Length == 0 || !group.StartsWith("PA" + installation, StringComparison.Ordinal)) return null;
        var code = group[(2 + installation.Length)..];
        if (code.Length == 0) return null;
        var comment = equipment.Comment.Trim();
        var identity = Regex.Match(comment, @"^(?<id>\d+)\s*-\s*(?<name>.+)$");
        var name = identity.Success ? identity.Groups["name"].Value.Trim() : comment;
        var decomposed = name.ToUpperInvariant().Normalize(NormalizationForm.FormD);
        var compact = new string(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && (char.IsLetterOrDigit(c) || c == '-')).ToArray());
        var start = compact.IndexOf(installation, StringComparison.Ordinal);
        if (start < 0 || compact.IndexOf(installation, start + installation.Length, StringComparison.Ordinal) >= 0) return null;
        var equipmentCode = compact[(start + installation.Length)..];
        // Match the complete bay code; an optional equipment suffix is separated by a dash.
        // C1 never matches C10, and BT1 never matches BT2.
        if (TextRules.Normalize(equipmentCode) != code
            && TextRules.Normalize(Regex.Replace(equipmentCode, @"-(?:S\d+|\d+)$", "")) != code) return null;
        return new RecoveredEquipment(equipment, identity.Success ? identity.Groups["id"].Value : "", name);
    }
}
