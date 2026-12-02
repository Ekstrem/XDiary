namespace GarminGateway.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;

/// <summary>
/// BE-140: консьюмер событий GarminGateway. Без него `garmin_sync_read` остаётся пустой
/// (класс BE-134/BE-138: события пишутся в `Commands."DomainEvents"`, проекции нет).
/// </summary>
public sealed class GarminGatewayEventConsumer : BackgroundService
{
    private readonly IEventBusConsumer _consumer;

    public GarminGatewayEventConsumer(IEventBusConsumer consumer, GarminGatewayEventStoreHandler storeHandler, GarminGatewayEventHandler handler)
    {
        _consumer = consumer;
        _consumer.Subscribe(storeHandler);
        _consumer.Subscribe(handler);
        Console.WriteLine("[consumer] subscribed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
