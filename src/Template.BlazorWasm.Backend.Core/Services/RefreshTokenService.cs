namespace Template.BlazorWasm.Services;

using System.Buffers.Text;
using System.Security.Cryptography;

using Template.BlazorWasm.Accessors;

public sealed class RefreshTokenService
{
    private const int TokenSize = 32;

    private readonly RefreshTokenAccessor refreshTokenAccessor;

    private readonly TimeProvider timeProvider;

    public RefreshTokenService(
        RefreshTokenAccessor refreshTokenAccessor,
        TimeProvider timeProvider)
    {
        this.refreshTokenAccessor = refreshTokenAccessor;
        this.timeProvider = timeProvider;
    }

    public async ValueTask<string> IssueAsync(string accountName, int expireDays)
    {
        var now = timeProvider.GetLocalNow().DateTime;

        // Delete expired
        await refreshTokenAccessor.DeleteExpiredAsync(now);

        var token = RandomNumberGenerator.GetBytes(TokenSize);
        await refreshTokenAccessor.InsertAsync(SHA256.HashData(token), accountName, now.AddDays(expireDays), now);

        return Base64Url.EncodeToString(token);
    }

    public async ValueTask<string?> ConsumeAsync(string token)
    {
        var hash = HashToken(token);
        if (hash is null)
        {
            return null;
        }

        var entity = await refreshTokenAccessor.QueryByHashAsync(hash);
        if (entity is null)
        {
            return null;
        }

        await refreshTokenAccessor.DeleteAsync(entity.Id);

        return entity.ExpireAt > timeProvider.GetLocalNow().DateTime ? entity.AccountName : null;
    }

    public async ValueTask RevokeAsync(string token)
    {
        var hash = HashToken(token);
        if (hash is not null)
        {
            await refreshTokenAccessor.DeleteByHashAsync(hash);
        }
    }

    private static byte[]? HashToken(string token)
    {
        if (!Base64Url.IsValid(token, out var length) || (length != TokenSize))
        {
            return null;
        }

        Span<byte> buffer = stackalloc byte[TokenSize];
        return Base64Url.TryDecodeFromChars(token, buffer, out _) ? SHA256.HashData(buffer) : null;
    }
}
