namespace Privacy.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;

/// <summary>
/// BE-140: консьюмер событий Privacy. Без него `pin_credential_read` остаётся пустой
/// (класс BE-134/BE-138: события пишутся в `Commands."DomainEvents"`, проекции нет).
/// </summary>
public sealed class PrivacyEventConsumer : BackgroundService
{
    private readonly IEventBusConsumer _consumer;

    public PrivacyEventConsumer(IEventBusConsumer consumer, PrivacyEventStoreHandler storeHandler, PrivacyEventHandler handler)
    {
        _consumer = consumer;
        _consumer.Subscribe(storeHandler);
        _consumer.Subscribe(handler);
        Console.WriteLine("[consumer] subscribed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
