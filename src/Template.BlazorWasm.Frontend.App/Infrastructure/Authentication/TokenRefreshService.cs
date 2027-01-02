namespace Template.BlazorWasm.Frontend.App.Infrastructure.Authentication;

public sealed class TokenRefreshService : IDisposable
{
    private readonly IHttpClientFactory httpClientFactory;

    private readonly TokenStore tokenStore;

    private readonly SemaphoreSlim semaphore = new(1, 1);

    public TokenRefreshService(
        IHttpClientFactory httpClientFactory,
        TokenStore tokenStore)
    {
        this.httpClientFactory = httpClientFactory;
        this.tokenStore = tokenStore;
    }

    public async ValueTask<string?> RefreshAsync(string? staleToken, CancellationToken cancellationToken = default)
    {
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            // Already refreshed
            var current = await tokenStore.GetTokenAsync();
            if (!String.IsNullOrEmpty(current) && (current != staleToken))
            {
                return current;
            }

            var refreshToken = await tokenStore.GetRefreshTokenAsync();
            if (String.IsNullOrEmpty(refreshToken))
            {
                return null;
            }

            using var client = httpClientFactory.CreateClient(ApiClientNames.Refresh);
            using var response = await client.PostAsJsonAsync(
                new Uri(ApiPaths.Refresh, UriKind.Relative),
                new AuthRefreshRequest(refreshToken),
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                await tokenStore.ClearAsync();
                return null;
            }

            var body = await response.Content.ReadFromJsonAsync<AuthRefreshResponse>(cancellationToken);
            if (body is null)
            {
                await tokenStore.ClearAsync();
                return null;
            }

            await tokenStore.SetTokenAsync(body.Token, body.RefreshToken);
            return body.Token;
        }
        finally
        {
            semaphore.Release();
        }
    }

    public void Dispose() => semaphore.Dispose();
}
