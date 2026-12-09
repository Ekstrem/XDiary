namespace GarminGateway.Application.Garmin;

/// <summary>
/// BE-178 шаг 2 (AR-168 §2, 08 §6 п.1): порт к Garmin Personal API — обмен ключа → OAuth, загрузка занятий.
/// Абстракция нужна, чтобы задание синка (шаг 3) и тесты не зависели от HTTP: интеграционные тесты
/// подставляют фейк, реальный клиент покрыт юнит-тестами на HttpMessageHandler.
/// </summary>
public interface IGarminPersonalApiClient
{
    /// <summary>Токен для ключа. Кэшируется на срок действия (≤23 ч); при 401 — сбрасывается и запрашивается заново.</summary>
    Task<string> GetTokenAsync(string apiKey, CancellationToken ct = default);

    /// <summary>Занятия за окно [from, to] (даты, yyyy-MM-dd). Одна страница; пагинацию ведёт вызывающий.</summary>
    Task<IReadOnlyList<GarminActivityDto>> GetActivitiesAsync(string apiKey, DateOnly from, DateOnly to, CancellationToken ct = default);
}
