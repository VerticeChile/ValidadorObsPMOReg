using System.Text.Json;
using ModelContextProtocol.Authentication;

static class RealIotTests
{
    public static async Task RunAsync()
    {
        var settings = RealIotSettings.Load(Path.Combine(AppContext.BaseDirectory, "real-iot.json"));
        var row = new ReviewRow(97, "S/E ALAMEDA", Fixture.Name, "Transformadores de poder",
            new Dictionary<string, string> { ["cantidadTerreno"] = "0", ["cantidad7T"] = "1", ["observacionAntumanque"] = "Preguntar si falta en Terreno" });
        var fixture = new Fixture();
        var reader = new RealIotReader(fixture, settings);
        await reader.InitializeAsync(default);
        var evidence = await reader.ReadAsync(row, default);
        Assert(evidence.Status == RealIotLookupStatus.Verified && fixture.Calls[0].Tool == "listar_contextos", "No se seleccionó contexto antes de consultar.");
        var decision = RealIotDecisionRules.Decide(evidence, settings.StateResponses);
        Assert(decision.Text == Fixture.Name + " (No incluido y marcado para eliminar, Motivo: EQUIPO NO EXISTE)", "Texto de Alameda incorrecto.");
        Assert(!decision.Text!.Contains("Fuente"), "Se filtró la procedencia en el texto final.");
        foreach (var (state, expected) in new[] { ("Pendiente Revisión", "No incluido, pendiente de validación en terreno"), ("Excluidos 7T", "No incluido") })
        {
            var changed = evidence with { Works = [evidence.Works[0] with { State = state, Reason = "Motivo real\n  fUeNtE: privado" }] };
            Assert(RealIotDecisionRules.Decide(changed, settings.StateResponses).Text == Fixture.Name + $" ({expected}, Motivo: Motivo real)", "Estado o limpieza incorrectos.");
        }
        Assert(RealIotDecisionRules.CleanReason("La fuente de alimentación falla.\r\nFuente: x\r\nOtra línea") == "La fuente de alimentación falla.\nOtra línea", "Se eliminó texto legítimo del motivo.");
        Assert(RealIotDecisionRules.Decide(evidence with { Works = [evidence.Works[0] with { Reason = "Fuente: x" }] }, settings.StateResponses).Status == "MissingReason", "Se inventó un motivo.");
        foreach (var state in new[] { "En Recepción PMO", "En Revisión PMO Regulatorio", "Otro estado" })
        foreach (var reason in new[] { "", "Fuente: x", "Un motivo que no debe mostrarse" })
        {
            var result = RealIotDecisionRules.Decide(evidence with { Works = [evidence.Works[0] with { State = state, Reason = reason }] }, settings.StateResponses);
            Assert(result.Status == "Resolved" && result.Text == Fixture.Name, "Otros estados deben mostrar sólo el nombre, incluso sin motivo.");
        }
        Assert(RealIotDecisionRules.Decide(evidence with { Works = [evidence.Works[0] with { State = "" }] }, settings.StateResponses).Text is null, "Un estado vacío no es un estado verificado.");

        var compactRow = row with { Group = "T2D S/E ALAMEDA 66/15 KV 30 MVA +UR" };
        Assert((await reader.ReadAsync(compactRow, default)).Status == RealIotLookupStatus.Verified, "No se normalizaron los espacios de la potencia.");
        Assert((await reader.ReadAsync(row with { Group = row.Group.Replace("30MVA", "2MVA") }, default)).Status == RealIotLookupStatus.EquipmentNotFound, "Se confundieron potencias.");
        Assert((await reader.ReadAsync(row with { Installation = "S/E OTRA" }, default)).Status == RealIotLookupStatus.EquipmentNotFound, "Se mezclaron instalaciones.");
        Assert(!RealIotNames.InstallationMatches(new("x", Fixture.Name, "#/S/E ALAMEDA SUR/Equipo", "eq2"), "S/E ALAMEDA"), "Se confundieron sitios por prefijo.");
        Assert(RealIotNames.Variants("TRANSFORMADOR DE PODER CHOCALAN 66/13.2 KV 2MVA", settings.NameVariants).Any(n => n.StartsWith("T3D S/E CHOCALAN")), "La sigla genérica se restringió a 2D.");

        var policy = ReviewPolicy.Load(Path.Combine(AppContext.BaseDirectory, "review-rules.json"));
        var context = new RuleContext(row, new("data/a.xlsx", true, []), null, policy, evidence, settings.StateResponses);
        Assert(ReviewRules.Apply(context, ReviewRules.Create(policy.RuleOrder))?.Text == decision.Text, "La regla remota no precede al pendiente.");
        Assert(RealIotRule.Evaluate(context with { Row = row with { Material = "pararrayos" } }) is null, "Se amplió Real-IOT a otro material.");
        Assert(RealIotRule.Evaluate(context with { Reference = context.Reference with { Equipment = [new("1", "transformadores_2d", "Local", row.Group, [], "1990-01-01")] } }) is null, "Se consultó el remoto pese a existir evidencia local.");
        Assert(ReviewRules.Apply(context with { RealIot = evidence with { Status = RealIotLookupStatus.QueryFailed } }, ReviewRules.Create(policy.RuleOrder))?.Kind == ObservationKind.PendingRealIot, "Un error se interpretó como ausencia definitiva.");
        var noWork = evidence with { Status = RealIotLookupStatus.WorkNotFound, Works = [] };
        var omitted = ReviewRules.Apply(context with { RealIot = noWork }, ReviewRules.Create(policy.RuleOrder));
        Assert(omitted?.Kind == ObservationKind.Suppressed && omitted.Text == "", "Sin trabajo 2026 debe detener las reglas y dejar AX vacía.");
        Assert(RealIotDecisionRules.Decide(noWork, settings.StateResponses).Status == "SkippedNoWork", "La omisión debe quedar identificada en la auditoría.");
        Assert(ReviewRules.Apply(context with { RealIot = evidence with { Status = RealIotLookupStatus.EquipmentNotFound, Candidates = [], Works = [] } }, ReviewRules.Create(policy.RuleOrder))?.Kind == ObservationKind.PendingRealIot, "No encontrar el equipo no equivale a verificar que no tiene trabajo.");

        foreach (var mode in new[] { "ambiguous-equipment", "missing-work", "ambiguous-work", "wrong-header", "bad-page", "wrong-winding" })
        {
            var fake = new Fixture { Mode = mode };
            var service = new RealIotReader(fake, settings);
            await service.InitializeAsync(default);
            var result = await service.ReadAsync(mode == "ambiguous-equipment" ? compactRow with { Group = compactRow.Group.Replace("30 MVA", "30  MVA") } : row, default);
            var expected = mode switch { "ambiguous-equipment" => RealIotLookupStatus.AmbiguousEquipment,
                "missing-work" => RealIotLookupStatus.WorkNotFound, "ambiguous-work" => RealIotLookupStatus.AmbiguousWork,
                "wrong-header" => RealIotLookupStatus.InconsistentData, "wrong-winding" => RealIotLookupStatus.EquipmentNotFound, _ => RealIotLookupStatus.QueryFailed };
            Assert(result.Status == expected, "Clasificación incorrecta: " + mode);
        }

        var pages = new TwoPageTools();
        var items = await RealIotPages.ReadAsync(pages, "buscar_equipos", new Dictionary<string, object?>(), "24", default);
        Assert(items.Count == 2 && pages.Calls == 2, "No se completó la paginación.");
        pages = new TwoPageTools { ChangedTotal = true };
        try { await RealIotPages.ReadAsync(pages, "buscar_equipos", new Dictionary<string, object?>(), "24", default); throw new Exception("Se aceptó un total cambiante."); }
        catch (InvalidDataException) { }
        var secret = new MemorySecret();
        var cache = new McpTokenCache(secret);
        await cache.StoreTokensAsync(new TokenContainer { AccessToken = "fixture-access", RefreshToken = "fixture-refresh", TokenType = "Bearer", ObtainedAt = DateTimeOffset.UtcNow,
            ClientId = "fixture-client", AuthorizationServer = "https://real-iot.test", TokenEndpointAuthMethod = "none" }, default);
        var restored = await new McpTokenCache(secret).GetTokensAsync(default);
        Assert(restored?.ClientId == "fixture-client" && restored.RefreshToken == "fixture-refresh" && restored.AuthorizationServer == "https://real-iot.test", "El registro y la renovación no sobreviven al reinicio.");
        var concurrent = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => await cache.GetTokensAsync(default)));
        Assert(concurrent.All(t => t?.ClientId == "fixture-client"), "La caché no admite lecturas concurrentes.");
        Assert(ConsoleOptions.Parse(["mcp", "login"]).McpCommand == "login", "No se interpreta el login.");
        Assert(ConsoleOptions.Parse(["a.xlsx", "reference.json", ".", "--real-iot"]).RealIotEnabled, "No se activa MCP.");
        try { ConsoleOptions.Parse(["a.xlsx", "reference.json", ".", "--real-iot-config", "x.json"]); throw new Exception("Se aceptó una opción sin activar MCP."); }
        catch (ArgumentException) { }
        Console.WriteLine("Pruebas MCP: estados, motivos, familias, identidades, contexto, paginación, errores y credenciales: correctas.");
    }

    public static void NativeSecretRoundTrip()
    {
        var account = "test-" + Guid.NewGuid().ToString("N");
        ISecretStore store = OperatingSystem.IsMacOS() ? new MacKeychainStore(account)
            : OperatingSystem.IsWindows() ? new WindowsCredentialStore(account) : new LinuxSecretStore(account);
        try
        {
            Assert(store.Read() is null, "La credencial de prueba ya existe.");
            store.Write("fixture-no-es-una-credencial-real");
            Assert(store.Read() == "fixture-no-es-una-credencial-real", "No se recuperó el secreto nativo.");
            store.Write("fixture-actualizada");
            Assert(store.Read() == "fixture-actualizada", "No se actualizó el secreto nativo.");
        }
        finally { store.Delete(); }
        Assert(store.Read() is null, "No se eliminó el secreto nativo de prueba.");
        Console.WriteLine("Almacén nativo de credenciales: escritura, lectura, actualización y limpieza correctas.");
    }

    private static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
    internal sealed class MemorySecret : ISecretStore
    {
        private string? value;
        public string? Read() => value;
        public void Write(string text) => value = text;
        public void Delete() => value = null;
    }
    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);
    private sealed class TwoPageTools : IRealIotTools
    {
        public int Calls;
        public bool ChangedTotal;
        public Task<JsonElement> CallAsync(string tool, IReadOnlyDictionary<string, object?> args, CancellationToken token)
        {
            Calls++;
            return Task.FromResult(Json(new { CONT_ID = "24", total = ChangedTotal && Calls == 2 ? 3 : 2, pagina = Calls, limite = 1,
                hay_mas = Calls == 1, datos = new[] { new { EQUI_ID = Calls.ToString() } } }));
        }
    }
    private sealed class Fixture : IRealIotTools
    {
        public const string Name = "T2D S/E ALAMEDA 66/15 kV 30MVA +UR";
        public string Mode = "normal";
        public List<(string Tool, IReadOnlyDictionary<string, object?> Args)> Calls = [];
        private static object Equipment(string id, string name, string type = "eq2") => new { EQUI_ID = id, EQUI_CODIGO = name, EQUI_TIEQ_ID = type, EQUI_JERARQUIA = "#/Subestaciones/S/E ALAMEDA/EQUIPOS NUEVOS/" + name };
        public Task<JsonElement> CallAsync(string tool, IReadOnlyDictionary<string, object?> args, CancellationToken token)
        {
            Calls.Add((tool, args));
            object[] data;
            var page = args.TryGetValue("pagina", out var p) ? Convert.ToInt32(p) : 1;
            if (tool == "listar_contextos") return Task.FromResult(Json(new { total = 1, pagina = page, limite = 100, hay_mas = false, datos = new[] { new { contexto_id = "24", nombre = "CGE Tx" } } }));
            if (args["contexto_id"]?.ToString() != "24") throw new Exception("Contexto incorrecto.");
            if (tool == "consultar_catalogos") data = [new { catalogo = "tipo_trabajo", id = "work2", nombre = "Levantamiento Infotecnica 2026 Transformador 2D" }, new { catalogo = "tipo_trabajo", id = "work3", nombre = "Levantamiento Infotecnica 2026 Transformador 3D" }];
            else if (tool == "buscar_trabajos")
            {
                if (args["tipo_id"]?.ToString() == "work3") data = Mode == "wrong-winding"
                    ? [new { TRAB_ID = "job3", TRAB_EQUI_ID = "other3", TRAB_TRTI_ID = "work3", estado = "Por Eliminar", equipo = Equipment("other3", "T3D S/E ALAMEDA otro", "eq3") }] : [];
                else
                {
                    var id = Mode == "missing-work" ? "other" : "eq1";
                    var list = new List<object> { new { TRAB_ID = "job1", TRAB_EQUI_ID = id, TRAB_TRTI_ID = "work2", estado = "Por Eliminar", equipo = Equipment(id, Name) } };
                    if (Mode == "ambiguous-work") list.Add(new { TRAB_ID = "job2", TRAB_EQUI_ID = "eq1", TRAB_TRTI_ID = "work2", estado = "Por Eliminar", equipo = Equipment("eq1", Name) });
                    data = list.ToArray();
                }
            }
            else if (tool == "buscar_equipos")
            {
                if (Mode == "bad-page") return Task.FromResult(Json(new { CONT_ID = "21", total = 0, pagina = page, hay_mas = false, datos = Array.Empty<object>() }));
                var list = new List<object> { Equipment("eq1", Name, Mode == "wrong-winding" ? "eq3" : "eq2"), Equipment("oocc", Name, "civil") };
                if (Mode == "ambiguous-equipment") list.Add(Equipment("eq2", Name.Replace("30MVA", "30 MVA")));
                if (args.TryGetValue("codigo", out var code)) list = list.Where(e => Json(e).GetProperty("EQUI_CODIGO").GetString()!.Contains(code!.ToString()!, StringComparison.OrdinalIgnoreCase)).ToList();
                if (args.TryGetValue("tipo_id", out var type)) list = list.Where(e => RealIotJson.Text(Json(e), "EQUI_TIEQ_ID") == type?.ToString()).ToList();
                data = list.ToArray();
            }
            else if (tool == "obtener_trabajo") return Task.FromResult(Json(new { CONT_ID = "24", VERSION = "version-1", trabajo = new {
                TRAB_ID = "job1", TRAB_EQUI_ID = Mode == "wrong-header" ? "other" : "eq1", TRAB_TRTI_ID = "work2",
                TRAB_OBSERVACIONESULTCAMBIO = "EQUIPO NO EXISTE\nFuente: no incluir", _lectura = new { equipo = Name, estado = "Por Eliminar" } } }));
            else throw new Exception("Herramienta inesperada: " + tool);
            return Task.FromResult(Json(new { CONT_ID = "24", total = data.Length, pagina = page, limite = 100, hay_mas = false, datos = data }));
        }
    }
}
