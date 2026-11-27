var context = new RuleContext(new ReviewRow(12, "S/E ALAMEDA", "PA S/E ALAMEDA BS2", "Barras"),
    new ReferenceData("data/SE_ALAMEDA_7T.xlsx", true,
    [new Equipment("9", "Barras", "Barra 66", "", ["PT S/E ALAMEDA 66kV"]),
     new Equipment("5", "Barras", "Barra 15", "", ["PT S/E ALAMEDA 15kV"])]));
var calls = new List<int>();
Observation? First(RuleContext _) { calls.Add(1); return null; }
Observation? Second(RuleContext _) { calls.Add(2); return new Observation("encontrada", ObservationKind.Match); }
Observation? Third(RuleContext _) { calls.Add(3); return new Observation("incorrecta", ObservationKind.Match); }
var result = ReviewRules.Apply(context, [First, Second, Third]);
if (result?.Text != "encontrada" || !calls.SequenceEqual([1, 2])) throw new Exception("Las reglas no respetan el orden o no se detienen.");
if (ReviewRules.Apply(context, [First]) is not null) throw new Exception("Una regla sin resultado debe devolver null.");
var reported = ReviewRules.ReportEquipment(context);
if (reported is null || !reported.Text.Contains("1 equipos") || !reported.Text.Contains("Barra 66") || reported.Text.Contains("Barra 15"))
    throw new Exception("La regla de barras no filtró por tensión.");
Console.WriteLine("Pruebas de orden, ausencia de resultado y selección de barras: correctas.");
