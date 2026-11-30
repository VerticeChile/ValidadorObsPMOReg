using ModelContextProtocol.Authentication;
using System.Text.Json;

sealed class McpTokenCache(ISecretStore store) : ITokenCache
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private bool loaded;
    private string? serialized;

    public async ValueTask<TokenContainer?> GetTokensAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (!loaded) { serialized = store.Read(); loaded = true; }
            return serialized is null ? null : JsonSerializer.Deserialize<TokenContainer>(serialized);
        }
        finally { gate.Release(); }
    }

    public async ValueTask StoreTokensAsync(TokenContainer tokens, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var value = JsonSerializer.Serialize(tokens);
            store.Write(value);
            serialized = value;
            loaded = true;
        }
        finally { gate.Release(); }
    }
}
