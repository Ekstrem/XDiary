namespace Portability.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;

/// <summary>
/// BE-140: консьюмер событий Portability. Без него `csv_document_read` остаётся пустой
/// (класс BE-134/BE-138: события пишутся в `Commands."DomainEvents"`, проекции нет).
/// </summary>
public sealed class PortabilityEventConsumer : BackgroundService
{
    private readonly IEventBusConsumer _consumer;

    public PortabilityEventConsumer(IEventBusConsumer consumer, PortabilityEventStoreHandler storeHandler, PortabilityEventHandler handler)
    {
        _consumer = consumer;
        _consumer.Subscribe(storeHandler);
        _consumer.Subscribe(handler);
        Console.WriteLine("[consumer] subscribed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
