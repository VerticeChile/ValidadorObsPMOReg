static class NewRulesTests
{
    public static void Run()
    {
        var policy = ReviewPolicy.Load(Path.Combine(AppContext.BaseDirectory, "review-rules.json"));
        var rules = ReviewRules.Create(policy.RuleOrder);
        ReviewRow Row(string group, string material, string terrain = "0", string original = "1", string observation = "Preguntar si falta en Terreno") =>
            new(10, "S/E ALAMEDA", "PA S/E ALAMEDA " + group, material, new Dictionary<string, string>
            {
                ["observacionAntumanque"] = observation, ["cantidadTerreno"] = terrain, ["cantidad7T"] = original
            });
        RuleContext Context(ReviewRow row, params Equipment[] equipment) => new(row, new("data/SE_ALAMEDA_7T.xlsx", true, equipment), null, policy);
        void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
        var relay = new Equipment("135", "reles-proteccion", "", "", [], "2023-07-31", "", "23886 - SP S/E ALAMEDA B3-S1");
        var relay2 = relay with { Row = "136", Comment = "23887 - SP S/E ALAMEDA B3-S2" };
        var commentContext = Context(Row("B3", "reles-proteccion"), relay, relay2);
        var text = ReviewRules.Apply(commentContext, rules)?.Text ?? "";
        Assert(text.Contains("sin nombre activo") && text.Contains("23886") && text.Contains("23887") && text.Contains("2 registros con entrada en operación 2023-07-31"), "No se recuperaron los relés de B3.");
        Assert(text.Contains("ID: 23886: SP S/E ALAMEDA B3-S1") && !text.Contains("comentario", StringComparison.OrdinalIgnoreCase), "La salida final no debe incluir explicaciones del procesamiento.");
        Assert(ReviewRules.Apply(commentContext with { LastOperationDate = new(2017, 12, 31) }, rules) is null,
            "Los relés posteriores al corte deben omitirse sin diagnosticarse como inexistentes.");
        var potential = new Equipment("204", "transformadores-potencial", "", "", [], "1992-01-01", "", "6490 - TP S/E ALAMEDA CT2");
        Assert(ReviewRules.Apply(Context(Row("CT2", "transformadores-potencial"), potential), rules)?.Text.Contains("6490") == true, "No se recuperó el equipo de CT2.");
        var wrongBay = potential with { Comment = "6488 - TP S/E ALAMEDA BT2" };
        Assert(ReviewRules.Apply(Context(Row("BT1", "transformadores-potencial"), wrongBay), rules)?.Text == "No existe en el levantamiento realizado ni en nuestros registros. Confirmar Zona", "BT2 se confundió con BT1.");
        Assert(CommentIdentification.Recover(relay with { Comment = "1 - SP S/E ALAMEDA C10" }, Row("C1", "reles-proteccion")) is null, "C10 se confundió con C1.");
        Assert(CommentIdentification.Recover(relay with { Comment = "1 - SP S/E OTRA B3" }, Row("B3", "reles-proteccion")) is null, "Se cruzaron instalaciones.");
        Assert(CommentIdentification.Recover(relay with { ActiveId = "123" }, Row("B3", "reles-proteccion")) is null, "Se recuperó un equipo que ya tiene ID_ACTIVOS.");
        var disconnect = new Equipment("24", "desconectadores", "DES S/E ALAMEDA 89BS1", "PA S/E ALAMEDA BS2", [], "1992-01-01");
        var quantities = Context(Row("BS2", "desconectadores", "2", "1", "Sobra Equipo en Terreno"), disconnect, disconnect with { Row = "25", Name = "DES S/E ALAMEDA BS2" });
        Assert(ReviewRules.Apply(quantities, rules)?.Text.Contains("CONFIRMAR CON TERRENO") == true, "No se detectó la diferencia de cantidades de BS2.");
        Assert(QuantityDifferenceRule.Evaluate(quantities with { Reference = quantities.Reference with { Equipment = [disconnect] } }) is null, "Se pidió confirmar eliminación sin respaldo de cantidades.");
        Assert(ReviewRules.Apply(Context(Row("CE-1", "pararrayos"), potential with { Group = "PA S/E ALAMEDA CE-1" }), rules)?.Kind == ObservationKind.Diagnostic, "Se confundieron las familias de equipos.");
        Assert(NotFoundRule.Evaluate(Context(Row("CE-1", "pararrayos", "1"))) is null, "Se afirmó ausencia pese a tener terreno.");
        var transformerRow = Row("unused", "Transformadores de poder") with { Group = "T2D S/E ALAMEDA 66/15 kV 30MVA +UR" };
        Assert(ReviewRules.Apply(Context(transformerRow), rules)?.Text == "No se encontró el equipo en la planilla de referencia. Pendiente consulta en Real-IOT", "Falta el diagnóstico pendiente de Real-IOT.");
        Assert(EquipmentMatching.SameFamily(new("3", "transformadores_2d", "", "", [], "sin fecha"), Context(transformerRow)), "No se aplicó el alias de la familia de transformadores.");
        var afterCut = disconnect with { OperationDate = "2023-07-31" };
        Assert(ReviewRules.Apply(Context(Row("BS2", "desconectadores"), afterCut) with { LastOperationDate = new(2017, 12, 31) }, rules) is null,
            "Un equipo encontrado pero filtrado se clasificó como inexistente.");
        try { ReviewRules.Create(["unknown"]); throw new Exception("Se admitió una regla desconocida."); }
        catch (InvalidDataException) { }
        Console.WriteLine("Pruebas de comentarios, cantidades, ausencias, Real-IOT y precedencia: correctas.");
    }
}
