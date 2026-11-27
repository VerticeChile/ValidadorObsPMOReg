if (args.Length is < 3 or > 4 || args.Contains("--help"))
{
    Console.WriteLine("Uso: Equipos.Referencias <revision.xlsx> <reference.json> <directorio-base> [salida.xlsx]");
    Console.WriteLine("Las rutas relativas se resuelven respecto al directorio base; la salida predeterminada es <nombre>.referencias.xlsx.");
    return args.Contains("--help") ? 0 : 1;
}
try
{
    var root = Path.GetFullPath(args[2]);
    string Resolve(string path) => Path.GetFullPath(path, root);
    var input = Resolve(args[0]);
    var mapping = Resolve(args[1]);
    var output = args.Length == 4 ? Resolve(args[3]) : Path.Combine(Path.GetDirectoryName(input)!, Path.GetFileNameWithoutExtension(input) + ".referencias.xlsx");
    if (input.Equals(output, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("La salida debe ser distinta del archivo de entrada.");
    if (File.Exists(output)) throw new InvalidOperationException($"La salida ya existe: {output}");

    using var workbook = new ExcelFile(input);
    var review = ReviewReader.Read(workbook);
    var references = new ReferenceReader(root, mapping);
    ReviewRule[] rules = [ReviewRules.ReportEquipment];
    var observations = new Dictionary<int, Observation>();
    foreach (var row in review.Rows)
    {
        var context = new RuleContext(row, references.Read(row.Installation));
        var observation = ReviewRules.Apply(context, rules);
        if (observation is not null) observations.Add(row.Number, observation);
    }
    ExcelOutput.Write(input, output, review, observations);
    var matched = observations.Values.Count(x => x.Kind == ObservationKind.Match);
    var missing = observations.Values.Count(x => x.Kind == ObservationKind.MissingReference);
    Console.WriteLine($"Salida: {output}\nRegistros: {review.Rows.Count}; con coincidencias: {matched}; sin coincidencia verificable: {review.Rows.Count - observations.Count}; sin referencia: {missing}.");
    return 0;
}
catch (Exception ex) { Console.Error.WriteLine($"Error: {ex.Message}"); return 1; }
