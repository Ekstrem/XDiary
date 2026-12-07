namespace Partners.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;

/// <summary>
/// E1: консьюмер событий Partners (по конвейеру Journal).
/// Хендлер пишет событие в event store и проектирует MV (UpsertAsync).
/// </summary>
public sealed class PartnerEventConsumer : BackgroundService
{
    private readonly IEventBusConsumer _consumer;

    public PartnerEventConsumer(IEventBusConsumer consumer, PartnerEventStoreHandler storeHandler, PartnerEventHandler handler)
    {
        _consumer = consumer;
        _consumer.Subscribe(storeHandler);
        _consumer.Subscribe(handler);
        Console.WriteLine("[consumer] subscribed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
