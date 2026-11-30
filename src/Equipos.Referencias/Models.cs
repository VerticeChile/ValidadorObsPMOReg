record ReviewRow(int Number, string Installation, string Group, string Material, IReadOnlyDictionary<string, string> Fields);
record Equipment(string Row, string Family, string Name, string Group, string[] Patios, string OperationDate, string ActiveId = "", string Comment = "");
record ReferenceData(string? RelativePath, bool FileExists, IReadOnlyList<Equipment> Equipment);
record RuleContext(ReviewRow Row, ReferenceData Reference, DateOnly? LastOperationDate = null, ReviewPolicy? Policy = null,
    RealIotEvidence? RealIot = null, IReadOnlyDictionary<string, string>? RealIotResponses = null);
record Observation(string Text, ObservationKind Kind);
enum ObservationKind { Match, MissingReference, Diagnostic, PendingRealIot, Suppressed }
delegate Observation? ReviewRule(RuleContext context);
