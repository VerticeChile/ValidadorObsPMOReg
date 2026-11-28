using System.IO.Compression;
using System.Xml.Linq;

sealed class ExcelFile : IDisposable
{
    public static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private readonly ZipArchive zip;
    private readonly List<string> strings;
    public ExcelFile(string path)
    {
        zip = ZipFile.OpenRead(path);
        var shared = zip.GetEntry("xl/sharedStrings.xml");
        if (shared == null) strings = [];
        else { using var s = shared.Open(); strings = XDocument.Load(s).Root!.Elements(Main + "si").Select(x => string.Concat(x.Descendants(Main + "t").Select(t => t.Value))).ToList(); }
    }
    public (string Path, XDocument Document) ReadSheet(string name)
    {
        XDocument Load(string path) { using var s = (zip.GetEntry(path) ?? throw new InvalidDataException($"Falta {path}")).Open(); return XDocument.Load(s, LoadOptions.PreserveWhitespace); }
        var workbook = Load("xl/workbook.xml");
        var sheet = workbook.Descendants(Main + "sheet").FirstOrDefault(x => (string?)x.Attribute("name") == name) ?? throw new InvalidDataException($"No existe la hoja {name}.");
        var id = (string?)sheet.Attribute(Rel + "id");
        var rels = Load("xl/_rels/workbook.xml.rels");
        var rel = rels.Root!.Elements().FirstOrDefault(x => (string?)x.Attribute("Id") == id) ?? throw new InvalidDataException("Falta relación de hoja.");
        var target = (string?)rel.Attribute("Target") ?? throw new InvalidDataException("Falta ruta de hoja.");
        var path = target.StartsWith('/') ? target.TrimStart('/') : new Uri(new Uri("http://local/xl/"), target).AbsolutePath.TrimStart('/');
        return (path, Load(path));
    }
    public string Value(XElement row, string column)
    {
        var cell = row.Elements(Main + "c").FirstOrDefault(c => (string?)c.Attribute("r") == column + (string?)row.Attribute("r"));
        if (cell == null) return "";
        var type = (string?)cell.Attribute("t"); var val = cell.Element(Main + "v")?.Value ?? "";
        if (type == "s" && int.TryParse(val, out var i) && i >= 0 && i < strings.Count) return strings[i];
        if (type == "inlineStr") return string.Concat(cell.Descendants(Main + "t").Select(t => t.Value));
        return val;
    }
    public bool IsNumeric(XElement row, string column)
    {
        var cell = row.Elements(Main + "c").FirstOrDefault(c => (string?)c.Attribute("r") == column + (string?)row.Attribute("r"));
        var type = (string?)cell?.Attribute("t");
        return cell is not null && (type is null or "n");
    }
    public bool Uses1904Dates()
    {
        using var stream = (zip.GetEntry("xl/workbook.xml") ?? throw new InvalidDataException("Falta xl/workbook.xml")).Open();
        var value = (string?)XDocument.Load(stream).Root?.Element(Main + "workbookPr")?.Attribute("date1904");
        return value is "1" or "true";
    }
    public void Dispose() => zip.Dispose();
}
