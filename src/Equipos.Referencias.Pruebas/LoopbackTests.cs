using System.Net;

static class LoopbackTests
{
    public static async Task RunAsync()
    {
        using var receiver = new LoopbackAuthorizationReceiver(new Uri("http://127.0.0.1:0/callback/"));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var waiting = receiver.WaitAsync("fixture-state", timeout.Token);
        using var invalid = await http.GetAsync(new Uri(receiver.Address, "?code=fixture&state=incorrecto"), timeout.Token);
        if (invalid.StatusCode != HttpStatusCode.BadRequest) throw new Exception("El receptor local aceptó un state inválido.");
        using var duplicate = await http.GetAsync(new Uri(receiver.Address, "?code=uno&code=dos&state=fixture-state"), timeout.Token);
        if (duplicate.StatusCode != HttpStatusCode.BadRequest) throw new Exception("El receptor aceptó códigos duplicados.");
        using var valid = await http.GetAsync(new Uri(receiver.Address, "?code=fixture-code&state=fixture-state&iss=https%3A%2F%2Freal-iot.fixture"), timeout.Token);
        var result = await waiting;
        if (!valid.IsSuccessStatusCode || result.Code != "fixture-code" || result.State != "fixture-state" || result.Iss != "https://real-iot.fixture")
            throw new Exception("No se recuperó la autorización del navegador.");
        Console.WriteLine("Retorno OAuth local sin permisos de administrador: validación de state, código único y emisor correctas.");
    }
}
