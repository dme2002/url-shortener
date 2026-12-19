using Microsoft.EntityFrameworkCore;
using UrlShortener.Infrastructure.Persistence;

namespace UrlShortener.UnitTests.Infrastructure;

public class MigrationTests
{
    [Fact]
    public void Las_migraciones_estan_al_dia_con_el_modelo()
    {
        // Compara el modelo con el último snapshot; no se conecta a ninguna base
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);

        Assert.False(
            db.Database.HasPendingModelChanges(),
            "El modelo cambió sin una migración. Crea una con: dotnet ef migrations add <Nombre>");
    }
}
