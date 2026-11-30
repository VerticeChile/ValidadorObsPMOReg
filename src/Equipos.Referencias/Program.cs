if (args.Contains("--help"))
{
    Console.WriteLine("Uso: Equipos.Referencias <revision.xlsx> <reference.json> <directorio-base> [salida.xlsx] [criterios.json] [--filtrar-fecha-2017] [--real-iot] [--real-iot-config archivo.json]");
    Console.WriteLine("Conexión inicial: Equipos.Referencias mcp login [--real-iot-config archivo.json]");
    Console.WriteLine("Otros comandos: mcp contextos; mcp logout. Sin --real-iot se ejecuta sólo el análisis local.");
    return 0;
}
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
try
{
    var options = ConsoleOptions.Parse(args);
    if (options.McpCommand is not null)
        await RealIotCommands.ExecuteAsync(options.McpCommand, RealIotSettings.Load(options.SettingsPath()), cancellation.Token);
    else await ReviewCommand.ExecuteAsync(options, cancellation.Token);
    return 0;
}
catch (OperationCanceledException) { Console.Error.WriteLine("Operación cancelada."); return 130; }
catch (Exception ex) { Console.Error.WriteLine($"Error: {ex.Message}"); return 1; }
