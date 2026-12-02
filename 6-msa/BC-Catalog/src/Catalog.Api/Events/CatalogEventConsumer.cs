namespace Catalog.Api.Events;

using DigiTFactory.Libraries.SeedWorks.Events;

/// <summary>
/// BE-138: консьюмер событий Catalog. Подписывает хендлер на in-memory шину;
/// хендлер проектирует read-модель (catalog_read) из changed-VO (UpsertAsync).
/// Без этой проекции catalog_read остаётся пустой: POST /catalog → 200, а GET /catalog → [],
/// GET /catalog/{id} → 404 (та же ошибка, что BE-134 у Client — запись есть, чтения нет).
/// </summary>
public sealed class CatalogEventConsumer : BackgroundService
{
    private readonly IEventBusConsumer _consumer;

    public CatalogEventConsumer(IEventBusConsumer consumer, CatalogEventStoreHandler storeHandler, CatalogEventHandler handler)
    {
        _consumer = consumer;
        _consumer.Subscribe(storeHandler);
        _consumer.Subscribe(handler);
        Console.WriteLine("[consumer] subscribed");
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
}
