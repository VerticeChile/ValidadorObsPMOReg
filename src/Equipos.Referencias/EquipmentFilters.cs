using System.Globalization;

static class EquipmentFilters
{
    public static IReadOnlyList<Equipment> ByOperationDate(IReadOnlyList<Equipment> equipment, DateOnly? lastDate) =>
        lastDate is null ? equipment : equipment.Where(item =>
            !DateOnly.TryParseExact(item.OperationDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            || date <= lastDate.Value).ToList();
}
