using UrlShortener.Application.Abstractions;
using UrlShortener.Application.Common;
using UrlShortener.Domain.ApiKeys;

namespace UrlShortener.Application.ApiKeys;

/// <param name="Key">La clave en claro. Es la única vez que existe fuera del cliente.</param>
/// <param name="ClaimedLinks">Links sin dueño que se asignaron a esta clave (solo a la primera).</param>
public sealed record CreateApiKeyResult(string Name, string Key, int ClaimedLinks);

public sealed class CreateApiKeyHandler(IApiKeyRepository repository, TimeProvider time)
{
    public async Task<Result<CreateApiKeyResult>> HandleAsync(string? name, CancellationToken ct)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > ApiKey.MaxNameLength)
            return Errors.ApiKeyNameInvalid;

        var key = ApiKeyToken.Generate();
        var claimed = await repository.TryAddAsync(name, ApiKeyToken.Hash(key), time.GetUtcNow().UtcDateTime, ct);

        return claimed is { } links
            ? new CreateApiKeyResult(name, key, links)
            : Errors.ApiKeyNameTaken;
    }
}

public sealed class RevokeApiKeyHandler(IApiKeyRepository repository, TimeProvider time)
{
    public async Task<Result<string>> HandleAsync(string? name, CancellationToken ct)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name))
            return Errors.ApiKeyNameInvalid;

        return await repository.TryRevokeAsync(name, time.GetUtcNow().UtcDateTime, ct)
            ? name
            : Errors.ApiKeyNotFound;
    }
}

public sealed class AuthenticateApiKeyHandler(IApiKeyRepository repository)
{
    /// <summary>Devuelve el ID de la clave, o null si no existe o está revocada.</summary>
    public async Task<long?> HandleAsync(string? token, CancellationToken ct) =>
        ApiKeyToken.IsWellFormed(token)
            ? await repository.FindActiveIdAsync(ApiKeyToken.Hash(token!), ct)
            : null;
}
