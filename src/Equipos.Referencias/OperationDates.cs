using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

static class OperationDates
{
    public static IReadOnlyList<(string Parameter, string Value)> FindColumns(ExcelFile source, XDocument sheet)
    {
        var header = sheet.Descendants(ExcelFile.Main + "row").FirstOrDefault(r => (string?)r.Attribute("r") == "2")
            ?? throw new InvalidDataException("Falta la fila de encabezados de Equipos Electricos.");
        var columns = header.Elements(ExcelFile.Main + "c")
            .Select(cell => Regex.Match((string?)cell.Attribute("r") ?? "", "^[A-Z]+"))
            .Where(match => match.Success).Select(match => match.Value)
            .ToDictionary(column => column, column => source.Value(header, column));
        var parameters = columns.Where(pair => Regex.IsMatch(pair.Value, "^Param_[0-9]+$", RegexOptions.IgnoreCase))
            .Select(pair => (Column: pair.Key, Number: pair.Value[6..])).ToList();
        if (parameters.Count == 0) throw new InvalidDataException("No se encontraron columnas Param_n.");
        return parameters.Select(parameter =>
        {
            var values = columns.Where(pair => string.Equals(pair.Value, "ValorParam_" + parameter.Number, StringComparison.OrdinalIgnoreCase)).ToList();
            if (values.Count != 1) throw new InvalidDataException($"No se encontró un único ValorParam_{parameter.Number}.");
            return (parameter.Column, values[0].Key);
        }).ToList();
    }

    public static string Read(ExcelFile source, XElement row, IReadOnlyList<(string Parameter, string Value)> columns, bool dates1904)
    {
        var dates = columns.Where(pair => TextRules.Normalize(source.Value(row, pair.Parameter)).Contains("FECHADEENTRADAENOPERACION", StringComparison.Ordinal))
            .Select(pair => Format(source.Value(row, pair.Value), source.IsNumeric(row, pair.Value), dates1904))
            .Distinct(StringComparer.Ordinal).ToList();
        return dates.Count switch { 0 => "sin fecha", 1 => dates[0], _ => "fechas en conflicto: " + string.Join(" / ", dates) };
    }

    public static string Format(string value, bool numeric, bool dates1904)
    {
        value = value.Trim();
        if (value.Length == 0) return "sin fecha";
        if (numeric && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial))
        {
            try
            {
                if (serial < 1 || serial > 2957003) return $"fecha no reconocida: {value}";
                var date = dates1904 ? new DateTime(1904, 1, 1).AddDays(serial) : DateTime.FromOADate(serial);
                return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            catch (ArgumentException) { return $"fecha no reconocida: {value}"; }
        }
        string[] formats = ["yyyy-MM-dd", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy"];
        return DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : $"fecha no reconocida: {value}";
    }
}
