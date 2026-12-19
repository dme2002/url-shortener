namespace UrlShortener.Domain.Clicks;

/// <summary>
/// Una visita a un link corto. Se guarda solo el host del referer (no la URL completa)
/// para no almacenar rutas o parámetros que puedan traer datos personales.
/// </summary>
public sealed class ClickEvent
{
    public const int MaxUserAgentLength = 512;
    public const int MaxRefererHostLength = 255;

    public long Id { get; private set; }
    public string Code { get; private set; } = null!;
    public DateTime ClickedAtUtc { get; private set; }
    public string? RefererHost { get; private set; }
    public string? UserAgent { get; private set; }

    // Requerido por EF Core
    private ClickEvent() { }

    public static ClickEvent Create(string code, DateTime clickedAtUtc, string? referer, string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("El código es obligatorio.");

        return new ClickEvent
        {
            Code = code,
            ClickedAtUtc = clickedAtUtc,
            RefererHost = ExtractHost(referer),
            UserAgent = Truncate(userAgent, MaxUserAgentLength)
        };
    }

    private static string? ExtractHost(string? referer)
    {
        if (string.IsNullOrWhiteSpace(referer)
            || !Uri.TryCreate(referer, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return null;

        return Truncate(uri.Host.ToLowerInvariant(), MaxRefererHostLength);
    }

    private static string? Truncate(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        value = value.Trim();
        return value.Length <= max ? value : value[..max];
    }
}
