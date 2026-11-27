using System.Xml.Linq;

sealed record ReviewDocument(string SheetPath, XDocument Sheet, IReadOnlyList<ReviewRow> Rows);

static class ReviewReader
{
    public static ReviewDocument Read(ExcelFile workbook)
    {
        var (path, sheet) = workbook.ReadSheet("Analisis Original");
        var rows = sheet.Descendants(ExcelFile.Main + "row").ToList();
        var header = rows.FirstOrDefault(r => (string?)r.Attribute("r") == "4")
            ?? throw new InvalidDataException("No se encontró la fila de encabezados 4.");
        if (workbook.Value(header, "Z") != "Instalacion" || workbook.Value(header, "AA") != "Grupo" || workbook.Value(header, "AB") != "Material_Final")
            throw new InvalidDataException("No se encontraron las columnas esperadas Z:AB en la fila 4.");
        if (rows.Any(r => workbook.Value(r, "AX").Length != 0))
            throw new InvalidDataException("La columna AX contiene datos; no se sobrescribirá.");
        var records = new List<ReviewRow>();
        foreach (var row in rows)
        {
            if (!int.TryParse((string?)row.Attribute("r"), out var number) || number < 5) continue;
            var installation = workbook.Value(row, "Z").Trim();
            var group = workbook.Value(row, "AA").Trim();
            var material = workbook.Value(row, "AB").Trim();
            if (installation.Length == 0 || group.Length == 0 || material.Length == 0 || installation == "Grand Total") continue;
            records.Add(new ReviewRow(number, installation, group, material));
        }
        return new ReviewDocument(path, sheet, records);
    }
}
