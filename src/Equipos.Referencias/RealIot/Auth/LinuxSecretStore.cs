using System.Diagnostics;

sealed class LinuxSecretStore(string account) : ISecretStore
{
    private const string Service = "cl.vertice.Equipos.Referencias.RealIot";
    public string? Read() => Run("lookup", null);
    public void Write(string value) => Run("store", value);
    public void Delete() => Run("clear", null);

    private string? Run(string command, string? value)
    {
        var start = new ProcessStartInfo("secret-tool") { RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(command);
        if (command == "store") start.ArgumentList.Add("--label=Equipos Referencias Real-IOT");
        foreach (var argument in new[] { "service", Service, "account", account }) start.ArgumentList.Add(argument);
        try
        {
            using var process = Process.Start(start) ?? throw new InvalidOperationException();
            if (value is not null) process.StandardInput.Write(value);
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(30000)) { process.Kill(true); throw new InvalidOperationException("Secret Service no respondió."); }
            Task.WaitAll(output, error);
            if (process.ExitCode == 0) return output.Result.Length == 0 ? null : output.Result.TrimEnd('\r', '\n');
            if (process.ExitCode == 1 && error.Result.Length == 0 && command is "lookup" or "clear") return null;
            throw new InvalidOperationException("Secret Service no está disponible o está bloqueado. Revisa el llavero y la sesión D-Bus.");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new InvalidOperationException("Instala secret-tool (libsecret-tools/libsecret) y habilita un llavero Secret Service en la sesión Linux.");
        }
    }
}
