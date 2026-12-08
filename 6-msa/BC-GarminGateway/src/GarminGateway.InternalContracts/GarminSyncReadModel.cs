using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
namespace GarminGateway.InternalContracts;
using XDiary.Contracts;
public sealed class GarminSyncReadModel : IReadModel<GarminGateway.Domain.IGarminGateway>
{
    public Guid Id { get; set; }
    // BE-140: версия события для stale-skip (QG-305).
    public long Version { get; set; }
    public Guid ClientId { get; set; }
    public string SourceId { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    // BE-178 шаг 5: с фазы 1 connected читается только из HasCredentials; ApiKey остаётся до фазы 2,
    // но проекция больше не пишет в него секрет (для новых событий — пустая строка).
    public bool HasCredentials { get; set; }
    // BE-142 (один токен): oauth_token убран из read-модели (миграция DropOauthTokenFromGarminSyncRead);
    // серверный маркер живёт только в Credentials агрегата до реального Garmin API.
    public string? OauthToken => null;
    public string TokenExpiry { get; set; } = string.Empty;
    public IReadOnlyList<string> Metrics { get; set; } = new List<string>();
    public int WindowDays { get; set; }
    public string LastSync { get; set; } = string.Empty;
    // BE-178: момент запуска последнего Sync (ключ троттлинга). Сам троттлинг читает агрегат, не проекцию;
    // здесь — для state/диагностики.
    public string LastSyncStartedAt { get; set; } = string.Empty;
}