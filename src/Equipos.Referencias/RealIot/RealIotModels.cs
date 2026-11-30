using System.Text.Json;

record RealIotEquipment(string Id, string Name, string Hierarchy, string TypeId);
record RealIotWork(string Id, string EquipmentId, string TypeId, string State, string Reason, string Version);
enum RealIotLookupStatus { Verified, EquipmentNotFound, AmbiguousEquipment, WorkNotFound, AmbiguousWork, InconsistentData, QueryFailed }
record RealIotEvidence(RealIotLookupStatus Status, IReadOnlyList<RealIotEquipment> Candidates,
    IReadOnlyList<RealIotWork> Works, string Detail = "");
record RealIotDecision(string Status, string? Text, string Detail);
interface IRealIotTools
{
    Task<JsonElement> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken cancellationToken);
}

static class RealIotJson
{
    public static string Text(JsonElement value, string name) => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var field)
        && field.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined) ? field.ToString() : "";

    public static RealIotEquipment Equipment(JsonElement item) => new(Text(item, "EQUI_ID"), Text(item, "EQUI_CODIGO"),
        Text(item, "EQUI_JERARQUIA"), Text(item, "EQUI_TIEQ_ID"));
}
