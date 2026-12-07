namespace SomaticSeries.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;

/// <summary>
/// BE-140: консьюмер событий SomaticSeries. Без него `somatic_read` остаётся пустой:
/// события пишутся в `Commands."DomainEvents"`, но проекции нет (класс BE-134/BE-138).
/// </summary>
public sealed class SomaticSeriesEventConsumer : BackgroundService
{
    private readonly IEventBusConsumer _consumer;

    public SomaticSeriesEventConsumer(IEventBusConsumer consumer, SomaticSeriesEventStoreHandler storeHandler, SomaticSeriesEventHandler handler)
    {
        _consumer = consumer;
        _consumer.Subscribe(storeHandler);
        _consumer.Subscribe(handler);
        Console.WriteLine("[consumer] subscribed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
