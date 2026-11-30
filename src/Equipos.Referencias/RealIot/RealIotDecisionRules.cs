using System.Text.RegularExpressions;

static class RealIotDecisionRules
{
    public static string CleanReason(string reason) => string.Join("\n", reason.Replace("\r\n", "\n").Replace('\r', '\n')
        .Split('\n').Where(line => !Regex.IsMatch(line, @"^\s*Fuente\s*:", RegexOptions.IgnoreCase))).Trim();

    public static RealIotDecision Decide(RealIotEvidence evidence, IReadOnlyDictionary<string, string> responses)
    {
        if (evidence.Status != RealIotLookupStatus.Verified)
            return new(evidence.Status.ToString(), null, evidence.Detail);
        if (evidence.Candidates.Count != 1 || evidence.Works.Count != 1)
            return new("InconsistentData", null, "No hay un único equipo y trabajo verificables.");
        var work = evidence.Works[0];
        var response = responses.SingleOrDefault(p => TextRules.Normalize(p.Key) == TextRules.Normalize(work.State)).Value;
        if (response is null) return new("UnsupportedState", null, "Estado sin texto acordado: " + work.State);
        var reason = CleanReason(work.Reason);
        if (reason.Length == 0) return new("MissingReason", null, "El motivo está vacío o sólo contiene líneas Fuente.");
        return new("Resolved", $"{evidence.Candidates[0].Name} ({response}, Motivo: {reason})", "");
    }
}
