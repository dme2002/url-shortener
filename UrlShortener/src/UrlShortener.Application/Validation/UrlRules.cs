using System.Text.RegularExpressions;
using UrlShortener.Application.Common;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.Application.Validation;

public static partial class UrlRules
{
    private static readonly HashSet<string> ReservedAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        "api", "health", "swagger", "admin", "login", "static", "assets"
    };

    [GeneratedRegex("^[a-zA-Z0-9_-]{3,32}$")]
    private static partial Regex CodeRegex();

    public static Error? ValidateLongUrl(string? url, ShortenerOptions options)
    {
        if (string.IsNullOrWhiteSpace(url))
            return Errors.UrlRequired;

        if (url.Length > ShortUrl.MaxLongUrlLength)
            return Errors.UrlTooLong;

        // Solo http/https: bloquea javascript:, data:, file:, ftp:, etc.
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(uri.Host))
            return Errors.UrlInvalid;

        // Evita loops de redirección hacia nuestro propio dominio
        if (Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseUri)
            && uri.Host.Equals(baseUri.Host, StringComparison.OrdinalIgnoreCase))
            return Errors.UrlSelfReference;

        foreach (var blocked in options.BlockedHosts)
        {
            if (uri.Host.Equals(blocked, StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith("." + blocked, StringComparison.OrdinalIgnoreCase))
                return Errors.UrlBlocked;
        }

        return null;
    }

    public static Error? ValidateAlias(string alias)
    {
        if (!IsWellFormedCode(alias))
            return Errors.AliasInvalid;

        if (ReservedAliases.Contains(alias))
            return Errors.AliasReserved;

        return null;
    }

    /// <summary>Sirve tanto para alias como para filtrar códigos basura antes de ir a Redis o a la base.</summary>
    public static bool IsWellFormedCode(string? code) =>
        !string.IsNullOrEmpty(code) && CodeRegex().IsMatch(code);
}
