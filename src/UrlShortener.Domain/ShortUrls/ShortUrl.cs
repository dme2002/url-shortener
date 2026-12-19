namespace UrlShortener.Domain.ShortUrls;

public sealed class ShortUrl
{
    public const int MaxLongUrlLength = 2048;
    public const int MaxCodeLength = 32;

    public string Code { get; private set; } = null!;
    public string LongUrl { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public bool IsCustomAlias { get; private set; }

    /// <summary>Clave dueña del link. Es null solo en links anteriores a las API keys.</summary>
    public long? ApiKeyId { get; private set; }

    // Requerido por EF Core
    private ShortUrl() { }

    public static ShortUrl Create(
        string code,
        string longUrl,
        DateTime createdAtUtc,
        DateTime? expiresAtUtc,
        bool isCustomAlias,
        long? apiKeyId = null)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > MaxCodeLength)
            throw new DomainException("El código es obligatorio y no puede exceder 32 caracteres.");

        if (string.IsNullOrWhiteSpace(longUrl) || longUrl.Length > MaxLongUrlLength)
            throw new DomainException("La URL es obligatoria y no puede exceder 2048 caracteres.");

        if (expiresAtUtc is not null && expiresAtUtc <= createdAtUtc)
            throw new DomainException("La fecha de expiración debe ser posterior a la creación.");

        return new ShortUrl
        {
            Code = code,
            LongUrl = longUrl,
            CreatedAtUtc = createdAtUtc,
            ExpiresAtUtc = expiresAtUtc,
            IsCustomAlias = isCustomAlias,
            ApiKeyId = apiKeyId
        };
    }

    public bool IsExpired(DateTime nowUtc) => ExpiresAtUtc is not null && ExpiresAtUtc <= nowUtc;
}
