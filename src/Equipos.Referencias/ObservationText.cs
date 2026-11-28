static class ObservationText
{
    public static string Report(string path, IReadOnlyList<Equipment> equipment)
    {
        var groups = equipment.GroupBy(e => e.OperationDate).Select(group =>
        {
            var names = group.Select(e => string.IsNullOrWhiteSpace(e.Name) ? $"[sin Nombre_ACTIVOS, fila {e.Row}]" : e.Name.Trim());
            var date = group.Key.StartsWith("sin fecha", StringComparison.Ordinal) || group.Key.StartsWith("fecha", StringComparison.Ordinal)
                ? group.Key : "con entrada en operación " + group.Key;
            return $"{group.Count()} {(group.Count() == 1 ? "registro" : "registros")} {date} ({string.Join(", ", names)})";
        });
        return $"En {Path.GetFileName(path)} existen {string.Join(", ", groups)}";
    }
}
