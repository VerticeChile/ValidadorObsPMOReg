// IIS de Real-IOT no responde a los POST HTTP/1.1 con Transfer-Encoding: chunked.
// Se conserva el cuerpo y se calcula Content-Length antes de enviarlo.
sealed class BufferedRequestHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
{
    public string? LastRequest { get; private set; }
    public System.Net.HttpStatusCode? LastStatus { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request.Method + " " + request.RequestUri?.AbsolutePath;
        LastStatus = null;
        if (request.Content is not null) await request.Content.LoadIntoBufferAsync(cancellationToken);
        var response = await base.SendAsync(request, cancellationToken);
        LastStatus = response.StatusCode;
        return response;
    }
}
