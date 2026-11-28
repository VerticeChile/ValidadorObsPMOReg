const string dateFilterOption = "--filtrar-fecha-2017";
var filterByDate = args.Contains(dateFilterOption);
var arguments = args.Where(argument => argument != dateFilterOption).ToArray();
if (arguments.Length is < 3 or > 5 || arguments.Any(argument => argument.StartsWith("--")))
{
    Console.WriteLine("Uso: Equipos.Referencias <revision.xlsx> <reference.json> <directorio-base> [salida.xlsx] [criterios.json] [--filtrar-fecha-2017]");
    Console.WriteLine("Las rutas relativas se resuelven respecto al directorio base; la salida predeterminada es <nombre>.referencias.xlsx.");
    Console.WriteLine("--filtrar-fecha-2017 omite equipos con fecha posterior a 2017-12-31; desactivado por defecto.");
    return args.Contains("--help") ? 0 : 1;
}
try
{
    var root = Path.GetFullPath(arguments[2]);
    string Resolve(string path) => Path.GetFullPath(path, root);
    var input = Resolve(arguments[0]);
    var mapping = Resolve(arguments[1]);
    var output = arguments.Length >= 4 ? Resolve(arguments[3]) : Path.Combine(Path.GetDirectoryName(input)!, Path.GetFileNameWithoutExtension(input) + ".referencias.xlsx");
    if (input.Equals(output, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("La salida debe ser distinta del archivo de entrada.");
    if (File.Exists(output)) throw new InvalidOperationException($"La salida ya existe: {output}");

    var criteriaPath = arguments.Length == 5 ? Resolve(arguments[4]) : Path.Combine(AppContext.BaseDirectory, "candidate-criteria.json");
    var configuration = CandidateConfiguration.Load(criteriaPath);
    using var workbook = new ExcelFile(input);
    var review = ReviewReader.Read(workbook, configuration);
    var references = new ReferenceReader(root, mapping);
    var policy = ReviewPolicy.Load(Path.Combine(AppContext.BaseDirectory, "review-rules.json"));
    var rules = ReviewRules.Create(policy.RuleOrder);
    var observations = new Dictionary<int, Observation>();
    var candidates = review.Rows.Where(row => CandidateCriteria.Matches(row, configuration.Criteria)).ToList();
    DateOnly? lastOperationDate = filterByDate ? new DateOnly(2017, 12, 31) : null;
    foreach (var row in candidates)
    {
        var reference = references.Read(row.Installation);
        var context = new RuleContext(row, reference, lastOperationDate, policy);
        var observation = ReviewRules.Apply(context, rules);
        if (observation is not null) observations.Add(row.Number, observation);
    }
    ExcelOutput.Write(input, output, review, observations);
    var matched = observations.Values.Count(x => x.Kind == ObservationKind.Match);
    var missing = observations.Values.Count(x => x.Kind == ObservationKind.MissingReference);
    var diagnostic = observations.Values.Count(x => x.Kind == ObservationKind.Diagnostic);
    Console.WriteLine($"Salida: {output}\nRegistros: {review.Rows.Count}; candidatos: {candidates.Count}; excluidos: {review.Rows.Count - candidates.Count}; con coincidencias: {matched}; diagnósticos: {diagnostic}; sin respuesta: {candidates.Count - observations.Count}; sin referencia: {missing}.");
    return 0;
}
catch (Exception ex) { Console.Error.WriteLine($"Error: {ex.Message}"); return 1; }
