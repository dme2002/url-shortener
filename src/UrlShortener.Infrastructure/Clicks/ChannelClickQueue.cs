using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using UrlShortener.Application.Abstractions;
using UrlShortener.Domain.Clicks;

namespace UrlShortener.Infrastructure.Clicks;

/// <summary>
/// Cola acotada en memoria. Si el worker se atrasa y se llena, preferimos perder clics
/// a que la redirección se ponga lenta o el proceso se quede sin memoria.
/// Limitación conocida: si el proceso muere de golpe, se pierden los clics que no se alcanzaron
/// a guardar (como máximo los de unos segundos). Para eso más adelante va SQS o Kafka.
/// </summary>
internal sealed class ChannelClickQueue(ILogger<ChannelClickQueue> logger) : IClickQueue
{
    public const int Capacity = 10_000;

    private readonly Channel<ClickEvent> _channel = Channel.CreateBounded<ClickEvent>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.Wait, // con TryWrite esto significa "devuelve false", no bloquea
            SingleReader = true,
            SingleWriter = false
        });

    private long _dropped;

    public ChannelReader<ClickEvent> Reader => _channel.Reader;

    public bool TryEnqueue(ClickEvent click)
    {
        if (_channel.Writer.TryWrite(click))
            return true;

        var dropped = Interlocked.Increment(ref _dropped);

        // Un log cada 1000 descartes para no inundar los logs justo cuando hay presión
        if (dropped % 1000 == 1)
            logger.LogWarning("Cola de clics llena, se han descartado {Dropped} clics en total", dropped);

        return false;
    }
}
