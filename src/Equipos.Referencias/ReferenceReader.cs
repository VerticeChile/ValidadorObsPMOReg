using System.Text.Json;

sealed class ReferenceReader
{
    private readonly string root;
    private readonly Dictionary<string, string?> references;
    private readonly Dictionary<string, IReadOnlyList<Equipment>> cache = new(StringComparer.Ordinal);

    public ReferenceReader(string root, string mappingFile)
    {
        this.root = root;
        var map = JsonSerializer.Deserialize<Dictionary<string, string?>>(File.ReadAllText(mappingFile))
            ?? throw new InvalidDataException("El JSON de referencias está vacío.");
        references = map.ToDictionary(x => TextRules.Normalize(x.Key), x => x.Value, StringComparer.Ordinal);
    }

    public ReferenceData Read(string installation)
    {
        if (!references.TryGetValue(TextRules.Normalize(installation), out var relative) || string.IsNullOrWhiteSpace(relative))
            return new ReferenceData(null, false, []);
        var path = Path.GetFullPath(relative, root);
        if (!File.Exists(path)) return new ReferenceData(relative, false, []);
        if (!cache.TryGetValue(path, out var equipment))
        {
            using var source = new ExcelFile(path);
            var (_, sheet) = source.ReadSheet("Equipos Electricos");
            var header = sheet.Descendants(ExcelFile.Main + "row").First(r => (string?)r.Attribute("r") == "2");
            string ColumnFor(string label) => header.Elements(ExcelFile.Main + "c")
                .Select(cell => new string(((string?)cell.Attribute("r") ?? "").TakeWhile(char.IsLetter).ToArray()))
                .Single(column => TextRules.Normalize(source.Value(header, column)) == TextRules.Normalize(label));
            var activeIdColumn = ColumnFor("ID_ACTIVOS");
            var commentColumn = ColumnFor("Comentario");
            var parameterColumns = OperationDates.FindColumns(source, sheet);
            var dates1904 = source.Uses1904Dates();
            equipment = sheet.Descendants(ExcelFile.Main + "row")
                .Where(r => int.TryParse((string?)r.Attribute("r"), out var number) && number >= 3)
                .Select(r => new Equipment((string?)r.Attribute("r") ?? "?", source.Value(r, "A"), source.Value(r, "F"), source.Value(r, "G"),
                    [source.Value(r, "H"), source.Value(r, "I"), source.Value(r, "J")], OperationDates.Read(source, r, parameterColumns, dates1904),
                    source.Value(r, activeIdColumn), source.Value(r, commentColumn)))
                .Where(e => !string.IsNullOrWhiteSpace(e.Family)).ToList();
            cache[path] = equipment;
        }
        return new ReferenceData(relative, true, equipment);
    }
}
