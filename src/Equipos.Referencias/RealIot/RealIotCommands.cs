static class RealIotCommands
{
    public static async Task ExecuteAsync(string command, RealIotSettings settings, CancellationToken cancellationToken)
    {
        if (command == "logout")
        {
            SecretStore.Create(settings).Delete();
            Console.WriteLine("Credenciales locales de Real-IOT eliminadas. La autorización en el servidor no fue revocada.");
            return;
        }
        await using var connection = await RealIotMcpConnection.ConnectAsync(settings, command == "login", cancellationToken);
        if (command == "login")
        {
            var context = await RealIotPages.SelectContextAsync(connection, settings.ContextName, cancellationToken);
            Console.WriteLine($"MCP autorizado. Contexto: {settings.ContextName} ({context}). Ya puedes usar --real-iot.");
            return;
        }
        var contexts = await RealIotPages.ReadAsync(connection, "listar_contextos", new Dictionary<string, object?>(), null, cancellationToken);
        foreach (var context in contexts) Console.WriteLine($"{RealIotJson.Text(context, "contexto_id")}: {RealIotJson.Text(context, "nombre")}");
    }
}
