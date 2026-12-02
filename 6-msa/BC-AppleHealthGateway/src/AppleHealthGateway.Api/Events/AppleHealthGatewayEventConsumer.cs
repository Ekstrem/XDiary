namespace AppleHealthGateway.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;

/// <summary>
/// BE-140: консьюмер событий AppleHealthGateway. Без него `apple_health_read` остаётся пустой
/// (класс BE-134/BE-138: события пишутся в `Commands."DomainEvents"`, проекции нет).
/// </summary>
public sealed class AppleHealthGatewayEventConsumer : BackgroundService
{
    private readonly IEventBusConsumer _consumer;

    public AppleHealthGatewayEventConsumer(IEventBusConsumer consumer, AppleHealthGatewayEventStoreHandler storeHandler, AppleHealthGatewayEventHandler handler)
    {
        _consumer = consumer;
        _consumer.Subscribe(storeHandler);
        _consumer.Subscribe(handler);
        Console.WriteLine("[consumer] subscribed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
