namespace UrlShortener.Domain.ApiKeys;

/// <summary>Clave de un cliente del API. Solo se guarda el hash: la clave original no se puede recuperar.</summary>
public sealed class ApiKey
{
    public const int MaxNameLength = 100;
    public const int HashLength = 32; // SHA-256

    public long Id { get; private set; }
    public string Name { get; private set; } = null!;
    public byte[] KeyHash { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }

    // Requerido por EF Core
    private ApiKey() { }

    public static ApiKey Create(string name, byte[] keyHash, DateTime createdAtUtc)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > MaxNameLength)
            throw new DomainException("El nombre es obligatorio y no puede exceder 100 caracteres.");

        if (keyHash.Length != HashLength)
            throw new DomainException("El hash de la clave debe ser SHA-256.");

        return new ApiKey { Name = name, KeyHash = keyHash, CreatedAtUtc = createdAtUtc };
    }
}
