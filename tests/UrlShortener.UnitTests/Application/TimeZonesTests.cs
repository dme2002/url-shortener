using System.Globalization;
using UrlShortener.Application.Common;

namespace UrlShortener.UnitTests.Application;

public class TimeZonesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("UTC")]
    public void Sin_nombre_usa_utc(string? name) =>
        Assert.Equal(TimeSpan.Zero, TimeZones.Find(name)!.BaseUtcOffset);

    [Theory]
    [InlineData("Marte/Olimpo")]
    [InlineData("America")]
    [InlineData("../../etc/passwd")]
    [InlineData("/etc/localtime")]
    [InlineData("America//Tegucigalpa")]
    public void Nombres_invalidos_devuelven_null(string name) => Assert.Null(TimeZones.Find(name));

    [Theory]
    [InlineData("America/Tegucigalpa", "2026-12-18", "2026-12-18T06:00")]
    [InlineData("Asia/Kathmandu", "2026-12-18", "2026-12-17T18:15")]
    [InlineData("America/New_York", "2026-11-01", "2026-11-01T04:00")] // el día que termina el horario de verano
    [InlineData("America/New_York", "2026-11-02", "2026-11-02T05:00")]
    [InlineData("America/Havana", "2026-03-08", "2026-03-08T05:00")] // la medianoche no existe: salta a la 01:00
    [InlineData("America/Havana", "2026-11-01", "2026-11-01T04:00")] // la medianoche ocurre dos veces
    public void Inicio_del_dia_local_en_utc(string zone, string day, string expectedUtc)
    {
        var start = TimeZones.Find(zone)!.StartOfDayUtc(DateOnly.Parse(day, CultureInfo.InvariantCulture));

        Assert.Equal(DateTime.Parse(expectedUtc, CultureInfo.InvariantCulture), start);
        Assert.Equal(DateTimeKind.Utc, start.Kind);
    }
}
