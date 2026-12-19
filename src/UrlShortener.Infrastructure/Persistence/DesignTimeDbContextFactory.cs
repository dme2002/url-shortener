using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace UrlShortener.Infrastructure.Persistence;

/// <summary>
/// Solo la usa "dotnet ef", para crear migraciones sin arrancar el API ni tener una base disponible.
/// Los comandos que sí se conectan (como "database update") necesitan --connection.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer().Options);
}
