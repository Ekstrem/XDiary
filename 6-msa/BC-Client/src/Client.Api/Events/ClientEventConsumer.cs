namespace Client.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;

/// <summary>
/// E1: консьюмер событий Client. Подписывает хендлер на in-memory шину;
/// хендлер проектирует read-модель (client_read) из changed-VO (UpsertAsync).
/// Без этой проекции client_read остаётся пустой и GET /clients/me отдаёт 404 (BE-134).
/// </summary>
public sealed class ClientEventConsumer : BackgroundService
{
    private readonly IEventBusConsumer _consumer;

    public ClientEventConsumer(IEventBusConsumer consumer, ClientEventStoreHandler storeHandler, ClientEventHandler handler)
    {
        _consumer = consumer;
        _consumer.Subscribe(storeHandler);
        _consumer.Subscribe(handler);
        Console.WriteLine("[consumer] subscribed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
