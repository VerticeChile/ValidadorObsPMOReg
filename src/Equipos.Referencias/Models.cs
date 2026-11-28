record ReviewRow(int Number, string Installation, string Group, string Material, IReadOnlyDictionary<string, string> Fields);
record Equipment(string Row, string Family, string Name, string Group, string[] Patios, string OperationDate);
record ReferenceData(string? RelativePath, bool FileExists, IReadOnlyList<Equipment> Equipment);
record RuleContext(ReviewRow Row, ReferenceData Reference);
record Observation(string Text, ObservationKind Kind);
enum ObservationKind { Match, MissingReference }
delegate Observation? ReviewRule(RuleContext context);
