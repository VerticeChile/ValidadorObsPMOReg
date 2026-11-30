using System.Text.Json;

sealed class RealIotReader(IRealIotTools tools, RealIotSettings settings)
{
    private string? contextId;
    private HashSet<string> workTypeIds = [];
    private HashSet<string> equipmentTypeIds = [];
    private readonly Dictionary<string, HashSet<string>> equipmentTypesByPrefix = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> prefixesByWorkType = new(StringComparer.Ordinal);
    private IReadOnlyList<JsonElement> jobs = [];
    private IReadOnlyList<RealIotEquipment>? inventory;

    public string ContextId => contextId ?? throw new InvalidOperationException("Primero se debe seleccionar el contexto.");

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        contextId = await RealIotPages.SelectContextAsync(tools, settings.ContextName, cancellationToken);
        var catalog = await RealIotPages.ReadAsync(tools, "consultar_catalogos", new Dictionary<string, object?>(), ContextId, cancellationToken);
        foreach (var name in settings.WorkTypes)
        {
            var ids = catalog.Where(item => RealIotJson.Text(item, "catalogo") == "tipo_trabajo"
                && RealIotNames.Exact(RealIotJson.Text(item, "nombre")) == RealIotNames.Exact(name))
                .Select(item => RealIotJson.Text(item, "id")).Where(id => id.Length > 0).ToArray();
            if (ids.Length == 0) throw new InvalidDataException("No se encontró el tipo de trabajo configurado: " + name);
            workTypeIds.UnionWith(ids);
            foreach (var id in ids) prefixesByWorkType[id] = settings.WorkTypePrefixes[name];
        }
        var allJobs = new List<JsonElement>();
        foreach (var typeId in workTypeIds)
        {
            var pageItems = await RealIotPages.ReadAsync(tools, "buscar_trabajos",
                new Dictionary<string, object?> { ["tipo_id"] = typeId }, ContextId, cancellationToken);
            if (pageItems.Any(j => RealIotJson.Text(j, "TRAB_TRTI_ID") != typeId || RealIotJson.Text(j, "TRAB_ID").Length == 0))
                throw new InvalidDataException("El MCP devolvió trabajos de otro tipo o sin ID.");
            allJobs.AddRange(pageItems);
            var familyIds = pageItems.Where(j => j.TryGetProperty("equipo", out var e) && e.ValueKind == JsonValueKind.Object)
                .Select(j => RealIotJson.Text(j.GetProperty("equipo"), "EQUI_TIEQ_ID")).Where(id => id.Length > 0).ToArray();
            foreach (var prefix in prefixesByWorkType[typeId])
            {
                var key = RealIotNames.Exact(prefix);
                if (!equipmentTypesByPrefix.TryGetValue(key, out var types)) equipmentTypesByPrefix[key] = types = [];
                types.UnionWith(familyIds);
            }
        }
        jobs = allJobs;
        equipmentTypeIds = jobs.Where(j => j.TryGetProperty("equipo", out var e) && e.ValueKind == JsonValueKind.Object)
            .Select(j => RealIotJson.Text(j.GetProperty("equipo"), "EQUI_TIEQ_ID")).Where(id => id.Length > 0).ToHashSet();
        if (equipmentTypeIds.Count == 0) throw new InvalidDataException("No se pudieron determinar los tipos de equipo del levantamiento configurado.");
    }

    public async Task<RealIotEvidence> ReadAsync(ReviewRow row, CancellationToken cancellationToken)
    {
        try
        {
            var primary = await RealIotPages.ReadAsync(tools, "buscar_equipos",
                new Dictionary<string, object?> { ["codigo"] = row.Group }, ContextId, cancellationToken);
            if (primary.Any(e => RealIotJson.Text(e, "EQUI_ID").Length == 0 || RealIotJson.Text(e, "EQUI_TIEQ_ID").Length == 0))
                throw new InvalidDataException("La búsqueda de equipos contiene IDs o tipos incompletos.");
            bool Compatible(RealIotEquipment equipment) => equipmentTypeIds.Contains(equipment.TypeId)
                && TypeMatchesName(row.Group, equipment.TypeId) && TypeMatchesName(equipment.Name, equipment.TypeId)
                && RealIotNames.InstallationMatches(equipment, row.Installation);
            var found = primary.Select(RealIotJson.Equipment).Where(Compatible)
                .Where(e => RealIotNames.Exact(e.Name) == RealIotNames.Exact(row.Group)).DistinctBy(e => e.Id).ToArray();
            if (found.Length == 0)
            {
                var names = RealIotNames.Variants(row.Group, settings.NameVariants).Select(RealIotNames.Compact).ToHashSet();
                found = (await InventoryAsync(cancellationToken)).Where(Compatible)
                    .Where(e => names.Contains(RealIotNames.Compact(e.Name))).DistinctBy(e => e.Id).ToArray();
            }
            if (found.Length == 0) return new(RealIotLookupStatus.EquipmentNotFound, [], [], "Sin coincidencia verificable por nombre o variantes configuradas.");
            if (found.Length != 1) return new(RealIotLookupStatus.AmbiguousEquipment, found, [], "Varios IDs compatibles; no se selecciona uno automáticamente.");
            var equipment = found[0];
            var matchingJobs = jobs.Where(j => RealIotJson.Text(j, "TRAB_EQUI_ID") == equipment.Id
                && workTypeIds.Contains(RealIotJson.Text(j, "TRAB_TRTI_ID"))).DistinctBy(j => RealIotJson.Text(j, "TRAB_ID")).ToArray();
            RealIotWork Summary(JsonElement j) => new(RealIotJson.Text(j, "TRAB_ID"), equipment.Id,
                RealIotJson.Text(j, "TRAB_TRTI_ID"), RealIotJson.Text(j, "estado"), "", "");
            if (matchingJobs.Length == 0) return new(RealIotLookupStatus.WorkNotFound, found, [], "Sin trabajo de los tipos Infotécnica 2026 configurados.");
            if (matchingJobs.Length != 1) return new(RealIotLookupStatus.AmbiguousWork, found, matchingJobs.Select(Summary).ToArray(), "Varios trabajos aplicables; no se elige por fecha ni estado.");
            var jobId = RealIotJson.Text(matchingJobs[0], "TRAB_ID");
            var header = await tools.CallAsync("obtener_trabajo", new Dictionary<string, object?>
            { ["contexto_id"] = ContextId, ["trabajo_id"] = jobId }, cancellationToken);
            if (RealIotJson.Text(header, "CONT_ID") != ContextId || !header.TryGetProperty("trabajo", out var work)
                || work.ValueKind != JsonValueKind.Object || !work.TryGetProperty("_lectura", out var labels) || RealIotJson.Text(work, "TRAB_EQUI_ID") != equipment.Id
                || RealIotJson.Text(work, "TRAB_ID") != jobId || RealIotJson.Text(work, "TRAB_TRTI_ID") != RealIotJson.Text(matchingJobs[0], "TRAB_TRTI_ID")
                || RealIotNames.Compact(RealIotJson.Text(labels, "equipo")) != RealIotNames.Compact(equipment.Name)
                || RealIotJson.Text(header, "VERSION").Length == 0)
                return new(RealIotLookupStatus.InconsistentData, found, [], "La cabecera no conserva el contexto, equipo, nombre, tipo o versión esperados.");
            var result = new RealIotWork(jobId, equipment.Id, RealIotJson.Text(work, "TRAB_TRTI_ID"),
                RealIotJson.Text(labels, "estado"), RealIotDecisionRules.CleanReason(RealIotJson.Text(work, "TRAB_OBSERVACIONESULTCAMBIO")),
                RealIotJson.Text(header, "VERSION"));
            return new(RealIotLookupStatus.Verified, found, [result]);
        }
        catch (OperationCanceledException) { throw; }
        catch (RealIotAuthenticationException) { throw; }
        catch (Exception ex) when (ex is InvalidDataException or HttpRequestException or RealIotQueryException)
        {
            return new(RealIotLookupStatus.QueryFailed, [], [], "Consulta incompleta o fallida; no acredita ausencia. " + ex.GetType().Name);
        }
    }

    private bool TypeMatchesName(string name, string typeId)
    {
        var stated = equipmentTypesByPrefix.Where(p => RealIotNames.Exact(name).StartsWith(p.Key + " ", StringComparison.Ordinal)).ToArray();
        return stated.Length == 0 || stated.Any(p => p.Value.Contains(typeId));
    }

    private async Task<IReadOnlyList<RealIotEquipment>> InventoryAsync(CancellationToken cancellationToken)
    {
        if (inventory is not null) return inventory;
        var items = new List<RealIotEquipment>();
        foreach (var typeId in equipmentTypeIds)
        {
            var equipment = (await RealIotPages.ReadAsync(tools, "buscar_equipos",
                new Dictionary<string, object?> { ["tipo_id"] = typeId }, ContextId, cancellationToken)).Select(RealIotJson.Equipment).ToArray();
            if (equipment.Any(e => e.TypeId != typeId || e.Id.Length == 0)) throw new InvalidDataException("El inventario tiene tipos o IDs inconsistentes.");
            items.AddRange(equipment);
        }
        inventory = items.DistinctBy(e => e.Id).ToArray();
        return inventory;
    }
}
