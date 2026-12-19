using System.Text.RegularExpressions;

namespace UrlShortener.Application.Common;

public static partial class TimeZones
{
    // Solo nombres IANA. El filtro importa: en Linux el nombre termina siendo una ruta de archivo
    [GeneratedRegex("^[A-Za-z0-9_+-]+(/[A-Za-z0-9_+-]+)*$")]
    private static partial Regex IanaNameRegex();

    /// <summary>Sin nombre devuelve UTC; con uno desconocido, null.</summary>
    public static TimeZoneInfo? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return TimeZoneInfo.Utc;

        return name.Length <= 64 && IanaNameRegex().IsMatch(name) && TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone)
            ? zone
            : null;
    }

    /// <summary>Instante UTC en que empieza un día local, también si ese día cambia la hora a medianoche.</summary>
    public static DateTime StartOfDayUtc(this TimeZoneInfo zone, DateOnly day)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);

        // El reloj saltó la medianoche (p. ej. de 00:00 a 01:00): el día empieza en la primera hora que existe
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(15);

        // La medianoche ocurre dos veces: vale la primera, que es la de mayor desfase
        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);

        return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
    }

    public static DateOnly LocalDate(this TimeZoneInfo zone, DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone));
}
