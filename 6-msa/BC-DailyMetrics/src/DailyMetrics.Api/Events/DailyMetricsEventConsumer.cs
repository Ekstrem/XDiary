namespace DailyMetrics.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;

/// <summary>
/// BE-140: консьюмер событий DailyMetrics. Без него `daily_metrics_read` остаётся пустой
/// (класс BE-134/BE-138: события пишутся в `Commands."DomainEvents"`, проекции нет).
/// </summary>
public sealed class DailyMetricsEventConsumer : BackgroundService
{
    private readonly IEventBusConsumer _consumer;

    public DailyMetricsEventConsumer(IEventBusConsumer consumer, DailyMetricsEventStoreHandler storeHandler, DailyMetricsEventHandler handler)
    {
        _consumer = consumer;
        _consumer.Subscribe(storeHandler);
        _consumer.Subscribe(handler);
        Console.WriteLine("[consumer] subscribed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
