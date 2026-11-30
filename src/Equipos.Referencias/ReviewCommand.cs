using System.Security.Cryptography;

static class ReviewCommand
{
    public static async Task ExecuteAsync(ConsoleOptions options, CancellationToken cancellationToken)
    {
        var root = Path.GetFullPath(options.Paths[2]);
        string Resolve(string path) => Path.GetFullPath(path, root);
        var input = Resolve(options.Paths[0]);
        var mapping = Resolve(options.Paths[1]);
        var output = options.Paths.Length >= 4 ? Resolve(options.Paths[3]) : Path.Combine(Path.GetDirectoryName(input)!, Path.GetFileNameWithoutExtension(input) + ".referencias.xlsx");
        if (input.Equals(output, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("La salida debe ser distinta del archivo de entrada.");
        if (File.Exists(output)) throw new InvalidOperationException($"La salida ya existe: {output}");
        var auditPath = Path.ChangeExtension(output, ".real-iot.audit.json");
        if (options.RealIotEnabled && File.Exists(auditPath)) throw new InvalidOperationException($"La auditoría ya existe: {auditPath}");

        var criteriaPath = options.Paths.Length == 5 ? Resolve(options.Paths[4]) : Path.Combine(AppContext.BaseDirectory, "candidate-criteria.json");
        var configuration = CandidateConfiguration.Load(criteriaPath);
        using var workbook = new ExcelFile(input);
        var review = ReviewReader.Read(workbook, configuration);
        var references = new ReferenceReader(root, mapping);
        var policy = ReviewPolicy.Load(Path.Combine(AppContext.BaseDirectory, "review-rules.json"));
        var rules = ReviewRules.Create(policy.RuleOrder);
        if (options.RealIotEnabled && (policy.RuleOrder.IndexOf("realIot") < 0
            || policy.RuleOrder.IndexOf("pendingRealIot") <= policy.RuleOrder.IndexOf("realIot")))
            throw new InvalidDataException("La regla realIot debe estar antes de pendingRealIot.");
        var settings = options.RealIotEnabled ? RealIotSettings.Load(options.SettingsPath()) : null;
        var observations = new Dictionary<int, Observation>();
        var audit = new List<RealIotAuditRow>();
        var candidates = review.Rows.Where(row => CandidateCriteria.Matches(row, configuration.Criteria)).ToList();
        DateOnly? lastOperationDate = options.FilterByDate ? new DateOnly(2017, 12, 31) : null;
        RealIotMcpConnection? connection = null;
        RealIotReader? remote = null;
        try
        {
            foreach (var row in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var context = new RuleContext(row, references.Read(row.Installation), lastOperationDate, policy);
                var observation = ReviewRules.Apply(context, rules);
                if (settings is not null && observation?.Kind == ObservationKind.PendingRealIot)
                {
                    if (remote is null)
                    {
                        Console.WriteLine("Consultando Real-IOT MCP para los transformadores pendientes...");
                        connection = await RealIotMcpConnection.ConnectAsync(settings, false, cancellationToken);
                        remote = new RealIotReader(connection, settings);
                        await remote.InitializeAsync(cancellationToken);
                    }
                    var evidence = await remote.ReadAsync(row, cancellationToken);
                    var decision = RealIotDecisionRules.Decide(evidence, settings.StateResponses);
                    observation = ReviewRules.Apply(context with { RealIot = evidence, RealIotResponses = settings.StateResponses }, rules);
                    audit.Add(new(row.Number, row.Installation, row.Group, row.Material, decision, evidence));
                    if (audit.Count % 10 == 0) Console.WriteLine($"Real-IOT: {audit.Count} filas consultadas; {audit.Count(a => !string.IsNullOrEmpty(a.Decision.Text))} resueltas.");
                }
                if (observation is not null && observation.Kind != ObservationKind.Suppressed) observations.Add(row.Number, observation);
            }
            if (settings is not null)
            {
                using var inputStream = File.OpenRead(input);
                var hash = Convert.ToHexString(SHA256.HashData(inputStream));
                RealIotAudit.Write(auditPath, new(input, hash, DateTimeOffset.UtcNow, settings.Endpoint.AbsoluteUri, settings.ContextName, remote?.ContextId, audit));
            }
            try { ExcelOutput.Write(input, output, review, observations); }
            catch { if (settings is not null) File.Delete(auditPath); throw; }
        }
        finally { if (connection is not null) await connection.DisposeAsync(); }
        var matched = observations.Values.Count(x => x.Kind == ObservationKind.Match);
        var missing = observations.Values.Count(x => x.Kind == ObservationKind.MissingReference);
        var diagnostic = observations.Values.Count(x => x.Kind is ObservationKind.Diagnostic or ObservationKind.PendingRealIot);
        Console.WriteLine($"Salida: {output}\nRegistros: {review.Rows.Count}; candidatos: {candidates.Count}; excluidos: {review.Rows.Count - candidates.Count}; con coincidencias: {matched}; diagnósticos: {diagnostic}; sin respuesta: {candidates.Count - observations.Count}; sin referencia: {missing}.");
        if (settings is not null) Console.WriteLine($"Real-IOT: {audit.Count} filas consultadas; {audit.Count(a => !string.IsNullOrEmpty(a.Decision.Text))} resueltas. Auditoría: {auditPath}");
    }
}
