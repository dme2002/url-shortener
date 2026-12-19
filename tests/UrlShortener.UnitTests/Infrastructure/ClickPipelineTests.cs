using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using UrlShortener.Application.Abstractions;
using UrlShortener.Domain.Clicks;
using UrlShortener.Infrastructure.Clicks;

namespace UrlShortener.UnitTests.Infrastructure;

public class ChannelClickQueueTests
{
    [Fact]
    public void Cola_llena_descarta_el_clic_sin_bloquear()
    {
        var queue = new ChannelClickQueue(NullLogger<ChannelClickQueue>.Instance);
        for (var i = 0; i < ChannelClickQueue.Capacity; i++)
            Assert.True(queue.TryEnqueue(Clicks.New()));

        Assert.False(queue.TryEnqueue(Clicks.New()));

        // Al liberar espacio vuelve a aceptar
        Assert.True(queue.Reader.TryRead(out _));
        Assert.True(queue.TryEnqueue(Clicks.New()));
    }
}

public class ClickFlushServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly ChannelClickQueue _queue = new(NullLogger<ChannelClickQueue>.Instance);
    private readonly RecordingClickRepository _repo = new();

    private ClickFlushService CreateService()
    {
        var provider = new ServiceCollection()
            .AddScoped<IClickRepository>(_ => _repo)
            .BuildServiceProvider();

        return new ClickFlushService(
            _queue,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ClickFlushService>.Instance);
    }

    private void Enqueue(int count)
    {
        for (var i = 0; i < count; i++)
            _queue.TryEnqueue(Clicks.New());
    }

    [Fact]
    public async Task Guarda_periodicamente_sin_esperar_al_apagado()
    {
        using var service = CreateService();
        await service.StartAsync(default);
        Enqueue(3);

        await _repo.Started.Task.WaitAsync(Timeout);

        Assert.Equal(new[] { 3 }, _repo.Batches);
        await service.StopAsync(default);
    }

    [Fact]
    public async Task Al_apagar_vacia_la_cola_en_lotes_de_500()
    {
        using var service = CreateService();
        await service.StartAsync(default);
        Enqueue(1200);

        await service.StopAsync(default);

        Assert.Equal(new[] { 500, 500, 200 }, _repo.Batches);
    }

    [Fact]
    public async Task Apagar_a_mitad_de_un_guardado_no_pierde_el_lote()
    {
        var release = new TaskCompletionSource();
        _repo.OnAdd = (_, ct) => release.Task.WaitAsync(ct);

        using var service = CreateService();
        await service.StartAsync(default);
        Enqueue(3);
        await _repo.Started.Task.WaitAsync(Timeout);

        var stopping = service.StopAsync(default);
        release.SetResult();
        await stopping.WaitAsync(Timeout);

        Assert.Equal(new[] { 3 }, _repo.Batches);
    }

    [Fact]
    public async Task Un_lote_fallido_no_detiene_los_siguientes()
    {
        _repo.OnAdd = (call, _) => call == 1
            ? throw new InvalidOperationException("base caída")
            : Task.CompletedTask;

        using var service = CreateService();
        await service.StartAsync(default);
        Enqueue(700);

        await service.StopAsync(default);

        Assert.Equal(new[] { 200 }, _repo.Batches);
    }
}

internal static class Clicks
{
    public static ClickEvent New() =>
        ClickEvent.Create("abc1234", new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc), null, null);
}

/// <summary>Anota el tamaño de cada lote que se alcanzó a guardar.</summary>
internal sealed class RecordingClickRepository : IClickRepository
{
    private int _calls;

    public ConcurrentQueue<int> Batches { get; } = new();
    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Func<int, CancellationToken, Task> OnAdd { get; set; } = (_, _) => Task.CompletedTask;

    public async Task AddRangeAsync(IReadOnlyCollection<ClickEvent> clicks, CancellationToken ct)
    {
        var count = clicks.Count;
        var pending = OnAdd(Interlocked.Increment(ref _calls), ct);

        if (!pending.IsCompleted)
        {
            Started.TrySetResult();
            await pending;
        }

        Batches.Enqueue(count);
        Started.TrySetResult();
    }

    public Task<ClickSummary> GetSummaryAsync(string code, DateTime fromUtc, TimeZoneInfo timeZone, int topReferrers, CancellationToken ct) =>
        throw new NotSupportedException();
}
