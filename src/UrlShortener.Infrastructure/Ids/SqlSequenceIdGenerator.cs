using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrlShortener.Application.Abstractions;
using UrlShortener.Infrastructure.Persistence;

namespace UrlShortener.Infrastructure.Ids;

/// <summary>
/// Reserva bloques de IDs desde una SEQUENCE de SQL Server y los reparte en memoria.
/// Solo va a la base una vez cada 1000 links, y varias réplicas del API nunca se pisan
/// porque cada una recibe un bloque distinto. Si una instancia se reinicia,
/// los IDs que no usó de su bloque se pierden, lo cual no tiene ningún costo real.
/// </summary>
internal sealed class SqlSequenceIdGenerator(IServiceScopeFactory scopeFactory) : IIdGenerator
{
    public const int BlockSize = 1000;

    private readonly SemaphoreSlim _lock = new(1, 1);
    private long _next = 1;
    private long _end; // _next > _end significa que el bloque está vacío

    public async ValueTask<long> NextAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            if (_next > _end)
            {
                var start = await FetchBlockStartAsync(ct);
                _next = start;
                _end = start + BlockSize - 1;
            }

            return _next++;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<long> FetchBlockStartAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // NEXT VALUE FOR no se puede usar dentro de subconsultas, por eso va con ADO.NET directo
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(ct);

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT NEXT VALUE FOR [dbo].[{AppDbContext.IdBlockSequence}]";

        var result = await command.ExecuteScalarAsync(ct);
        return Convert.ToInt64(result);
    }
}
