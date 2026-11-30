using System.Text.Json;
using System.Text.Json.Serialization;

record RealIotAuditRow(int Row, string Installation, string Group, string Material, RealIotDecision Decision, RealIotEvidence Evidence);
record RealIotAuditDocument(string Input, string InputSha256, DateTimeOffset QueriedAt, string Endpoint,
    string ContextName, string? ContextId, IReadOnlyList<RealIotAuditRow> Rows);

static class RealIotAudit
{
    public static void Write(string path, RealIotAuditDocument document)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
            File.WriteAllText(temporary, JsonSerializer.Serialize(document, options));
            File.Move(temporary, path, false);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
