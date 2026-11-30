var context = new RuleContext(new ReviewRow(12, "S/E ALAMEDA", "PA S/E ALAMEDA BS2", "Barras", new Dictionary<string, string> { ["obs"] = "Preguntar si falta en Terreno" }),
    new ReferenceData("data/SE_ALAMEDA_7T.xlsx", true,
    [new Equipment("9", "Barras", "Barra 66", "", ["PT S/E ALAMEDA 66kV"], "1992-01-01"),
     new Equipment("5", "Barras", "Barra 15", "", ["PT S/E ALAMEDA 15kV"], "2023-07-31")]));
var calls = new List<int>();
Observation? First(RuleContext _) { calls.Add(1); return null; }
Observation? Second(RuleContext _) { calls.Add(2); return new Observation("encontrada", ObservationKind.Match); }
Observation? Third(RuleContext _) { calls.Add(3); return new Observation("incorrecta", ObservationKind.Match); }
var result = ReviewRules.Apply(context, [First, Second, Third]);
if (result?.Text != "encontrada" || !calls.SequenceEqual([1, 2])) throw new Exception("Las reglas no respetan el orden o no se detienen.");
if (ReviewRules.Apply(context, [First]) is not null) throw new Exception("Una regla sin resultado debe devolver null.");
var reported = EquipmentReportRule.Evaluate(context);
if (reported is null || !reported.Text.Contains("1 registro con entrada en operación 1992-01-01") || !reported.Text.Contains("Barra 66") || reported.Text.Contains("Barra 15"))
    throw new Exception("La regla de barras no filtró por tensión.");
var nonBars = context with
{
    Row = context.Row with { Material = "desconectadores" },
    Reference = context.Reference with { Equipment =
    [new Equipment("24", "desconectadores", "DES 1", "PA S/E ALAMEDA BS2", [], "1992-01-01"),
     new Equipment("25", "desconectadores", "DES 2", "PA S/E ALAMEDA BS2", [], "2023-07-31"),
     new Equipment("26", "desconectadores", "DES 3", "OTRO", ["PA S/E ALAMEDA BS2"], "1992-01-01"),
     new Equipment("27", "desconectadores", "DES 4", "PA S/E ALAMEDA BS2", [], "sin fecha")] }
};
var resultDates = EquipmentReportRule.Evaluate(nonBars)?.Text ?? throw new Exception("Falta resultado para el paño.");
if (!resultDates.Contains("1992-01-01 (DES 1)") || !resultDates.Contains("2023-07-31 (DES 2)") || !resultDates.Contains("sin fecha (DES 4)") || resultDates.Contains("DES 3"))
    throw new Exception("Error al agrupar fechas o filtrar por paño.");
if (OperationDates.Format("31/07/2023", false, false) != "2023-07-31" || OperationDates.Format("sin dato", false, false) != "fecha no reconocida: sin dato" || OperationDates.Format("", false, false) != "sin fecha")
    throw new Exception("Error al interpretar fechas.");
var criteria = new List<Criterion> { new("obs", "notEmpty", null), new("obs", "notEquals", "Sin Observación") };
var config = new CandidateConfiguration(new() { ["obs"] = new("AK", 2, "Observación Antumanque") }, criteria);
config.Validate();
if (!CandidateCriteria.Matches(context.Row, criteria)) throw new Exception("Se esperaba un candidato.");
if (CandidateCriteria.Matches(context.Row with { Fields = new Dictionary<string, string> { ["obs"] = " sin observación " } }, criteria)) throw new Exception("Sin Observación debe excluirse.");
if (CandidateCriteria.Matches(context.Row with { Fields = new Dictionary<string, string> { ["obs"] = "   " } }, criteria)) throw new Exception("Una observación vacía debe excluirse.");
var invalid = new CandidateConfiguration(config.Fields, [new("inexistente", "equals", "x")]);
try { invalid.Validate(); throw new Exception("La configuración inválida no se rechazó."); }
catch (InvalidDataException) { }
var datedEquipment = new List<Equipment>
{
    new("1", "desconectadores", "Anterior", "PA S/E ALAMEDA BS2", [], "1992-01-01"),
    new("2", "desconectadores", "Límite", "PA S/E ALAMEDA BS2", [], "2017-12-31"),
    new("3", "desconectadores", "Posterior", "PA S/E ALAMEDA BS2", [], "2018-01-01"),
    new("4", "desconectadores", "Desconocida", "PA S/E ALAMEDA BS2", [], "sin fecha"),
    new("5", "desconectadores", "Inválida", "PA S/E ALAMEDA BS2", [], "fecha no reconocida: x")
};
if (!EquipmentFilters.ByOperationDate(datedEquipment, null).SequenceEqual(datedEquipment))
    throw new Exception("El filtro desactivado debe conservar todos los equipos.");
var filtered = EquipmentFilters.ByOperationDate(datedEquipment, new DateOnly(2017, 12, 31));
if (!filtered.Select(item => item.Name).SequenceEqual(["Anterior", "Límite", "Desconocida", "Inválida"]))
    throw new Exception("El filtro debe excluir únicamente fechas posteriores al corte.");
var filteredContext = nonBars with { Reference = nonBars.Reference with { Equipment = filtered } };
var filteredReport = EquipmentReportRule.Evaluate(filteredContext)?.Text ?? throw new Exception("Falta resultado filtrado.");
if (filteredReport.Contains("Posterior") || !filteredReport.Contains("2017-12-31 (Límite)"))
    throw new Exception("La observación no respeta el filtro de fecha.");
if (EquipmentReportRule.Evaluate(nonBars with { Reference = nonBars.Reference with { Equipment = [] } }) is not null)
    throw new Exception("Sin equipos elegibles, la regla debe ceder sin escribir observación.");
Console.WriteLine("Pruebas de selección, reglas, barras y filtro de fechas: correctas.");

NewRulesTests.Run();
await RealIotTests.RunAsync();
await McpOAuthTests.RunAsync();
if (args.Contains("--native-secrets"))
{
    RealIotTests.NativeSecretRoundTrip();
    await LoopbackTests.RunAsync();
}
