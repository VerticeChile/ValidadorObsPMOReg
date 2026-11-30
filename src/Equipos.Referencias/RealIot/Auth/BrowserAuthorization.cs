using System.Diagnostics;
using System.Web;
using ModelContextProtocol.Authentication;

static class BrowserAuthorization
{
    public static async Task<AuthorizationResult?> AuthorizeAsync(AuthorizationCallbackContext context, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        using var receiver = new LoopbackAuthorizationReceiver(context.RedirectUri);
        Console.WriteLine("Autoriza Equipos Referencias en el navegador. Si no se abre, usa esta URL:");
        Console.WriteLine(context.AuthorizationUri.AbsoluteUri);
        OpenBrowser(context.AuthorizationUri);
        var expectedState = HttpUtility.ParseQueryString(context.AuthorizationUri.Query)["state"];
        try
        {
            return await receiver.WaitAsync(expectedState ?? throw new RealIotAuthenticationException("El proveedor OAuth no informó state."), timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { throw new RealIotAuthenticationException("La autorización no se completó en cinco minutos. Ejecuta 'mcp login' para reintentar."); }
    }

    private static void OpenBrowser(Uri uri)
    {
        try
        {
            if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
            {
                var start = new ProcessStartInfo(OperatingSystem.IsMacOS() ? "/usr/bin/open" : "xdg-open") { UseShellExecute = false };
                start.ArgumentList.Add(uri.AbsoluteUri);
                Process.Start(start)?.Dispose();
            }
            else Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception) { /* La URL ya está visible para abrirla manualmente. */ }
    }
}
