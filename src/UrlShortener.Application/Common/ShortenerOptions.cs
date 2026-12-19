namespace UrlShortener.Application.Common;

public sealed class ShortenerOptions
{
    public const string SectionName = "Shortener";

    /// <summary>Dominio público con el que se arman los links cortos, por ejemplo https://sho.rt</summary>
    public string BaseUrl { get; set; } = "http://localhost:8080";

    /// <summary>
    /// Parámetros de <see cref="Domain.Codes.ShortCodeEncoder"/>. Son obligatorios y propios de cada despliegue;
    /// se generan con "codes generate". Cambiarlos con links ya creados puede producir códigos repetidos.
    /// </summary>
    public long? CodeMultiplier { get; set; }

    public long? CodeOffset { get; set; }

    /// <summary>Tiempo máximo que un link vive en Redis.</summary>
    public int CacheTtlMinutes { get; set; } = 60;

    /// <summary>Dominios que no se permiten como destino (incluye sus subdominios).</summary>
    public string[] BlockedHosts { get; set; } = [];
}
