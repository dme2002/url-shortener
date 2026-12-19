using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UrlShortener.Application.Abstractions;
using UrlShortener.Domain.Clicks;

namespace UrlShortener.Infrastructure.Clicks;

/// <summary>
/// Cada 2 segundos vacía la cola y guarda los clics en lotes de hasta 500.
/// Insertar 500 filas en un solo SaveChanges es muchísimo más barato que 500 inserts sueltos.
/// </summary>
internal sealed class ClickFlushService(
    ChannelClickQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ClickFlushService> logger) : BackgroundService
{
    private const int MaxBatchSize = 500;
    private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(FlushInterval);

        // Los guardados no usan stoppingToken: si la app se apaga a mitad de un lote, cancelarlo
        // perdería clics que ya salieron de la cola. En su lugar tienen un plazo para terminar.
        using var flushCts = new CancellationTokenSource();
        using var onStopping = stoppingToken.Register(() => flushCts.CancelAfter(ShutdownTimeout));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                await DrainAsync(flushCts.Token);
        }
        catch (OperationCanceledException)
        {
            // La app se está apagando
        }

        // Último vaciado al apagar para no perder lo que quedó en memoria
        try
        {
            await DrainAsync(flushCts.Token);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Se agotó el tiempo guardando clics al apagar");
        }
    }

    private async Task DrainAsync(CancellationToken ct)
    {
        var batch = new List<ClickEvent>(MaxBatchSize);

        while (true)
        {
            while (batch.Count < MaxBatchSize && queue.Reader.TryRead(out var click))
                batch.Add(click);

            if (batch.Count == 0)
                return;

            await FlushAsync(batch, ct);
            batch.Clear();
        }
    }

    private async Task FlushAsync(List<ClickEvent> batch, CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IClickRepository>();
            await repository.AddRangeAsync(batch, ct);
            logger.LogDebug("Guardados {Count} clics", batch.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // No reintentamos para no acumular memoria si la base está caída.
            // En la versión con SQS el mensaje volvería a la cola por sí solo.
            logger.LogError(ex, "No se pudieron guardar {Count} clics", batch.Count);
        }
    }
}
