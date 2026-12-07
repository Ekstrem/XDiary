using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using DigiTFactory.Libraries.SeedWorks.Definition;
using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;

namespace XDiary.Contracts;

/// <summary>
/// ADR-037 / BE-169: метрики существующих DTF-адаптеров, а не вторая реализация шины.
/// Лейблы ограничены BC/именем команды/handler/operation; PII, SQL, URL и тела событий запрещены.
/// Метры создаются после MeterProvider тем же hosted service, что и XDiary.Process.
/// </summary>
public static class DependencyMetrics
{
    public const string EventBusMeterName = "XDiary.EventBus";
    public const string ResilienceMeterName = "XDiary.Resilience";

    private static readonly object Sync = new();
    private static readonly ConcurrentDictionary<Guid, long> PublishStarted = new();
    private static readonly ConcurrentDictionary<string, int> OutboxDepths = new();

    private static Counter<long>? _published;
    private static Counter<long>? _delivered;
    private static Counter<long>? _errors;
    private static Counter<long>? _eventRetries;
    private static Histogram<double>? _deliveryLag;
    private static ObservableGauge<int>? _outboxDepth;

    private static Counter<long>? _resilienceRetries;
    private static Counter<long>? _circuitOpen;
    private static Counter<long>? _timeouts;
    private static Counter<long>? _fallbacks;

    internal static void EnsureMeters()
    {
        if (_published is not null) return;
        lock (Sync)
        {
            if (_published is not null) return;
            var version = typeof(DependencyMetrics).Assembly.GetName().Version?.ToString() ?? "1.0";

            var eventBus = new Meter(EventBusMeterName, version);
            _published = eventBus.CreateCounter<long>("eventbus_publish_total", description: "Domain events published by BusAdapter.");
            _delivered = eventBus.CreateCounter<long>("eventbus_delivery_total", description: "Domain events delivered to a live projection handler.");
            _errors = eventBus.CreateCounter<long>("eventbus_errors_total", description: "Live projection handler failures.");
            _eventRetries = eventBus.CreateCounter<long>("eventbus_retry_total", description: "Retries in the existing event/outbox adapters.");
            _deliveryLag = eventBus.CreateHistogram<double>("eventbus_delivery_lag_seconds", unit: "s", description: "In-process lag from BusAdapter publish to live handler completion.");
            _outboxDepth = eventBus.CreateObservableGauge("eventbus_outbox_depth", ObserveOutboxDepth, description: "Unprocessed rows observed by the existing outbox dispatcher.");

            var resilience = new Meter(ResilienceMeterName, version);
            _resilienceRetries = resilience.CreateCounter<long>("resilience_retry_total", description: "Retries of existing resilience/retry paths.");
            _circuitOpen = resilience.CreateCounter<long>("resilience_circuit_open_total", description: "Circuit-open transitions; zero until Polly circuits are used.");
            _timeouts = resilience.CreateCounter<long>("resilience_timeout_total", description: "Timeout policy executions; zero until Polly timeouts are used.");
            _fallbacks = resilience.CreateCounter<long>("resilience_fallback_total", description: "Fallback policy executions; zero until Polly fallbacks are used.");

            // Нулевые измерения — реальный baseline при отсутствии Polly, не имитация событий.
            _resilienceRetries.Add(0, new KeyValuePair<string, object?>("operation", "none"));
            _circuitOpen.Add(0, new KeyValuePair<string, object?>("operation", "none"));
            _timeouts.Add(0, new KeyValuePair<string, object?>("operation", "none"));
            _fallbacks.Add(0, new KeyValuePair<string, object?>("operation", "none"));
            OutboxDepths["partners.outbox"] = 0;
        }
    }

    public static void EventPublishStarted<T>(IDomainEvent<T> domainEvent) where T : IBoundedContext
    {
        PublishStarted[KeyOf(domainEvent)] = Stopwatch.GetTimestamp();
        CleanupPublishMarkers();
    }

    public static void EventPublished<T>(IDomainEvent<T> domainEvent) where T : IBoundedContext
        => _published?.Add(1, Tags(domainEvent, null));

    public static void EventPublishFailed<T>(IDomainEvent<T> domainEvent) where T : IBoundedContext
    {
        PublishStarted.TryRemove(KeyOf(domainEvent), out _);
        _errors?.Add(1, Tags(domainEvent, "BusAdapter"));
    }

    /// <summary>Обёртка только live OnNext; rebuild вызывает HandleAsync напрямую и не попадает в delivery.</summary>
    public static async Task TrackDelivery<T>(IDomainEvent<T> domainEvent, string handler, Func<Task> action)
        where T : IBoundedContext
    {
        try
        {
            await action().ConfigureAwait(false);
            if (PublishStarted.TryRemove(KeyOf(domainEvent), out var started))
            {
                _deliveryLag?.Record(Stopwatch.GetElapsedTime(started).TotalSeconds, Tags(domainEvent, handler));
            }
            _delivered?.Add(1, Tags(domainEvent, handler));
        }
        catch
        {
            _errors?.Add(1, Tags(domainEvent, handler));
            throw;
        }
    }

    public static void EventBusRetry(string operation)
    {
        _eventRetries?.Add(1, new KeyValuePair<string, object?>("operation", operation));
        ResilienceRetry(operation);
    }

    public static void OutboxDepth(string operation, int depth)
        => OutboxDepths[operation] = depth;

    private static IEnumerable<Measurement<int>> ObserveOutboxDepth()
        => OutboxDepths.Select(pair => new Measurement<int>(pair.Value, new KeyValuePair<string, object?>("operation", pair.Key)));

    public static void ResilienceRetry(string operation)
        => _resilienceRetries?.Add(1, new KeyValuePair<string, object?>("operation", operation));

    public static void ResilienceTimeout(string operation)
        => _timeouts?.Add(1, new KeyValuePair<string, object?>("operation", operation));

    public static void ResilienceFallback(string operation)
        => _fallbacks?.Add(1, new KeyValuePair<string, object?>("operation", operation));

    private static TagList Tags<T>(IDomainEvent<T> domainEvent, string? handler) where T : IBoundedContext
    {
        var tags = new TagList
        {
            { "bounded_context", domainEvent.ContextName ?? typeof(T).Name },
            { "event_type", domainEvent.Command?.CommandName ?? "unknown" } // legacy outbox DomainEvent может нести null command
        };
        if (handler is not null) tags.Add("handler", handler);
        return tags;
    }

    private static Guid KeyOf<T>(IDomainEvent<T> domainEvent) where T : IBoundedContext
        => domainEvent.Command?.CorrelationToken ?? domainEvent.Id;

    private static void CleanupPublishMarkers()
    {
        if (PublishStarted.Count < 1024) return;
        foreach (var pair in PublishStarted)
        {
            if (Stopwatch.GetElapsedTime(pair.Value).TotalMinutes > 5)
                PublishStarted.TryRemove(pair.Key, out _);
        }
    }
}
