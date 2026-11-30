sealed record ConsoleOptions(string? McpCommand, bool RealIotEnabled, bool FilterByDate, string? RealIotConfig, string[] Paths)
{
    public static ConsoleOptions Parse(string[] args)
    {
        var paths = new List<string>();
        var live = false;
        var date = false;
        string? config = null;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--real-iot" when !live: live = true; break;
                case "--filtrar-fecha-2017" when !date: date = true; break;
                case "--real-iot-config" when config is null && i + 1 < args.Length && !args[i + 1].StartsWith("--"):
                    config = args[++i]; break;
                default:
                    if (args[i].StartsWith("--")) throw new ArgumentException("Opción desconocida, repetida o sin valor: " + args[i]);
                    paths.Add(args[i]); break;
            }
        }
        if (paths.FirstOrDefault() == "mcp")
        {
            if (paths.Count != 2 || paths[1] is not ("login" or "contextos" or "logout") || live || date)
                throw new ArgumentException("Uso: mcp <login|contextos|logout> [--real-iot-config archivo.json]");
            return new(paths[1], false, false, config, []);
        }
        if (paths.Count is < 3 or > 5 || config is not null && !live)
            throw new ArgumentException("Se requieren las rutas de revisión, referencias y directorio base; --real-iot-config requiere --real-iot.");
        return new(null, live, date, config, paths.ToArray());
    }

    public string SettingsPath() => RealIotConfig is null ? Path.Combine(AppContext.BaseDirectory, "real-iot.json")
        : Path.GetFullPath(RealIotConfig, McpCommand is null ? Path.GetFullPath(Paths[2]) : Environment.CurrentDirectory);
}
