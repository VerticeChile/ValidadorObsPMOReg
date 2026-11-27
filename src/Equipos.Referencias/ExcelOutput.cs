using System.IO.Compression;
using System.Xml.Linq;

static class ExcelOutput
{
    public static void Write(string input, string output, ReviewDocument document, IReadOnlyDictionary<int, Observation> observations)
    {
        var rows = document.Sheet.Descendants(ExcelFile.Main + "row").ToList();
        SetCell(rows.First(r => (string?)r.Attribute("r") == "4"), "AX", "Equipos reportados en planilla");
        foreach (var row in rows)
            if (int.TryParse((string?)row.Attribute("r"), out var number) && observations.TryGetValue(number, out var observation))
                SetCell(row, "AX", observation.Text);

        var dimension = document.Sheet.Root?.Element(ExcelFile.Main + "dimension");
        if (dimension?.Attribute("ref") is XAttribute dimensionRef)
        {
            var parts = dimensionRef.Value.Split(':');
            var end = parts[^1];
            var endColumn = new string(end.TakeWhile(char.IsLetter).ToArray());
            int Number(string col) => col.Aggregate(0, (number, c) => number * 26 + c - 'A' + 1);
            if (Number(endColumn) < Number("AX"))
                dimensionRef.Value = (parts.Length > 1 ? parts[0] : "A1") + ":AX" + new string(end.SkipWhile(char.IsLetter).ToArray());
        }
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.Copy(input, output, false);
        try
        {
            using var archive = ZipFile.Open(output, ZipArchiveMode.Update);
            var old = archive.GetEntry(document.SheetPath) ?? throw new InvalidDataException("No se encontró la hoja en el archivo de salida.");
            old.Delete();
            using var stream = archive.CreateEntry(document.SheetPath, CompressionLevel.Optimal).Open();
            document.Sheet.Save(stream, SaveOptions.DisableFormatting);
        }
        catch { File.Delete(output); throw; }
    }
static void SetCell(XElement row, string column, string value)
{
    var ns = ExcelFile.Main; var rowNumber = (string?)row.Attribute("r"); var address = column + rowNumber;
    var old = row.Elements(ns + "c").FirstOrDefault(c => (string?)c.Attribute("r") == address);
    var cell = new XElement(ns + "c", new XAttribute("r", address), new XAttribute("t", "inlineStr"), new XElement(ns + "is", new XElement(ns + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), value)));
    if (old != null) old.ReplaceWith(cell);
    else
    {
        int Col(string cellRef) { int x = 0; foreach (var c in cellRef.TakeWhile(char.IsLetter)) x = x * 26 + c - 'A' + 1; return x; }
        var next = row.Elements(ns + "c").FirstOrDefault(c => Col((string?)c.Attribute("r") ?? "") > Col(address));
        if (next == null) row.Add(cell); else next.AddBeforeSelf(cell);
    }
}
}
