using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace XDiary.Tests.E2E;

/// <summary>
/// TE-050 (по запросу @BE 2026-11-13 15:42): контрактные тесты мягкого удаления партнёра.
///
/// Что проверяем (список @BE, `15:11`, + инвариант @AR §11 `HistoryStaysResolvable`):
///   1. удалённый партнёр исчезает из `GET /api/v1/partners`;
///   2. повторный `POST /partners/{id}/remove` — идемпотентен (не 5xx, второй раз не ошибка);
///   3. `GET /api/v1/partners/{id}` после удаления → 404 (или 403 — владелец проверяется раньше);
///   4. `HistoryStaysResolvable`: запись журнала, ссылающаяся на удалённого партнёра, **всё ещё
///      показывает его имя** (имя в записи не хранится — только `id`, поэтому удаление обязано
///      быть мягким; физическое удаление осиротило бы историю);
///   5. (перенесено в доменные тесты @BE) «старые строки без `DeletedAt` читаются» — проверить
///      через HTTP нельзя, это состояние БД; у @BE есть `Partners.Domain.Tests`.
///
/// Формат — как у остального E2E (`[ApiFact]`, `E2EInfra`): без `XDIARY_E2E_BASE_URL` тесты
/// пропускаются с причиной, а не падают. Удаление партнёра — **необратимое** на уровне данных,
/// поэтому каждый тест создаёт собственного партнёра и не трогает чужих.
/// </summary>
public class PartnerSoftDeleteTests
{
    /// <summary>Сессия с ожиданием готовности Partners за шлюзом (BE-162): сразу после deploy сервис поднимается 35–45 с, первый запрос без этого даёт 504.</summary>
    private static async Task<HttpClient> SessionAsync() => await E2EInfra.AuthorizedSessionAsync("api/v1/partners");

    /// <summary>Создаёт партнёра и возвращает его id. Два шага: регистрация (имя) → профиль (пол) — контракт E7.</summary>
    private static async Task<Guid> CreatePartnerAsync(HttpClient c, string name)
    {
        var reg = await c.PostAsJsonAsync("api/v1/partners", new { name });
        var body = await reg.Content.ReadAsStringAsync();
        // BE-162: код И тело — «Expected OK / Actual GatewayTimeout» без тела не отличало 504 шлюза от 500 сервиса.
        Assert.True(reg.IsSuccessStatusCode, $"POST /api/v1/partners → {(int)reg.StatusCode}: {body}");
        using var doc = JsonDocument.Parse(body);
        var id = doc.RootElement.GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, id);
        return id;
    }

    private static async Task<List<Guid>> ListPartnerIdsAsync(HttpClient c)
    {
        var r = await c.GetAsync("api/v1/partners");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        var ids = new List<Guid>();
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            if (e.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.String)
                ids.Add(idProp.GetGuid());
        }
        return ids;
    }

    [ApiFact]
    public async Task Remove_PartnerDisappearsFromList()
    {
        var c = await SessionAsync();
        var name = "TE-soft-" + Guid.NewGuid().ToString("N")[..8];
        var id = await CreatePartnerAsync(c, name);

        var before = await ListPartnerIdsAsync(c);
        Assert.Contains(id, before);

        var remove = await c.PostAsJsonAsync($"api/v1/partners/{id}/remove", new { });
        Assert.Equal(HttpStatusCode.OK, remove.StatusCode);

        // BE-162: read-модель догоняет команду асинхронно — ждём условие, а не «первый GET после remove».
        var gone = await E2EInfra.WaitUntilAsync(
            async () => !(await ListPartnerIdsAsync(c)).Contains(id),
            "удалённый партнёр исчез из GET /partners");
        Assert.True(gone, $"партнёр {id} остаётся в GET /partners после remove");
    }

    [ApiFact]
    public async Task Remove_IsIdempotent_SecondCallIsNotServerError()
    {
        var c = await SessionAsync();
        var id = await CreatePartnerAsync(c, "TE-soft-idem-" + Guid.NewGuid().ToString("N")[..8]);

        var first = await c.PostAsJsonAsync($"api/v1/partners/{id}/remove", new { });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // Идемпотентность: второй вызов не должен превращаться в 5xx и не должен «оживлять» партнёра.
        var second = await c.PostAsJsonAsync($"api/v1/partners/{id}/remove", new { });
        Assert.InRange((int)second.StatusCode, 200, 499);

        var gone = await E2EInfra.WaitUntilAsync(
            async () => !(await ListPartnerIdsAsync(c)).Contains(id),
            "повторный remove не оживил партнёра");
        Assert.True(gone, $"партнёр {id} снова в GET /partners после повторного remove");
    }

    [ApiFact]
    public async Task Remove_ThenGet_ReturnsNotFoundOrForbidden_NotOk()
    {
        var c = await SessionAsync();
        var id = await CreatePartnerAsync(c, "TE-soft-get-" + Guid.NewGuid().ToString("N")[..8]);

        var remove = await c.PostAsJsonAsync($"api/v1/partners/{id}/remove", new { });
        Assert.Equal(HttpStatusCode.OK, remove.StatusCode);

        // 404 — «нет такого»; 403 — если проверка владельца идёт раньше выборки. 200 — дефект:
        // удалённый партнёр продолжает отдаваться как живой. Read-модель догоняет асинхронно — ждём условие.
        HttpStatusCode last = HttpStatusCode.OK;
        var notOk = await E2EInfra.WaitUntilAsync(
            async () => { last = (await c.GetAsync($"api/v1/partners/{id}")).StatusCode; return last is HttpStatusCode.NotFound or HttpStatusCode.Forbidden; },
            "GET удалённого партнёра отдаёт 404/403");
        Assert.True(notOk, $"после Remove ожидали 404/403, получили {(int)last}");
    }

    /// <summary>
    /// TE-050 кейс (4): история остаётся разрешимой (ADR-028 §11 `HistoryStaysResolvable`).
    ///
    /// **Состояние на 2026-11-13: pending — пройти не может.** Проверено `origin`:
    /// `JournalReadModel`/`IJournalAnemicModel` содержат только `Root.Partners` — `IReadOnlyList&lt;string&gt;`
    /// с **id**, а `git grep -i partnername -- 6-msa` даёт **0** совпадений.
    ///
    /// **Триггер — ВНЕШНИЙ флаг, а не наблюдаемое поведение** (@AR 2026-11-13 17:35): тест по поведению
    /// («имени нет → warning») сам себя выключил бы при регресс, то есть перестал бы проверять
    /// `HistoryStaysResolvable` ровно в момент поломки. Поэтому:
    ///   * env `XDIARY_PARTNERS_DIRECTORY` ≠ `1` → `::warning::[spec][pending:PartnersDirectory]` и выход;
    ///   * env = `1` (ставит @DO в CI, когда проекция выкачена) → **строго**: имя обязано быть и до, и после
    ///     мягкого удаления. Пропажа имени — красный тест, а не тихое предупреждение.
    /// Шаблон тот же, что `XDIARY_STRICT_UNKNOWN_FIELDS=1` в `Point9b`.
    /// </summary>
    [ApiFact]
    public async Task Remove_PartnerInExistingJournalRecord_StillResolvable()
    {
        var projectionReady = (Environment.GetEnvironmentVariable("XDIARY_PARTNERS_DIRECTORY") ?? "").Trim() == "1";
        if (!projectionReady)
        {
            Console.WriteLine(
                "::warning::[spec][pending:PartnersDirectory] " +
                "кейс ожидает выкатки partners_directory: журнал отдаёт только id партнёров " +
                "(0 совпадений по partnername в 6-msa). Включение — внешним флагом, а не поведением: " +
                "поставьте XDIARY_PARTNERS_DIRECTORY=1 в job (@DO), когда проекция выкачена; тогда ассерт строгий.");
            return;
        }

        var c = await SessionAsync();
        var partnerName = "TE-soft-hist-" + Guid.NewGuid().ToString("N")[..8];
        var partnerId = await CreatePartnerAsync(c, partnerName);

        // Реальный контракт журнала (проверено по JournalController, вписан @AR в api-index.yaml):
        //   POST /journal/records            — без тела, создаёт черновик
        //   POST /journal/records/{id}/partners { partnerId } — привязка партнёра (строка, не Guid)
        var create = await c.PostAsync("api/v1/journal/records", null);
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var recordId = created.RootElement.TryGetProperty("id", out var idProp)
            ? idProp.GetGuid()
            : created.RootElement.GetProperty("Id").GetGuid();

        var addPartner = await c.PostAsJsonAsync(
            $"api/v1/journal/records/{recordId}/partners",
            new { partnerId = partnerId.ToString() });
        Assert.Equal(HttpStatusCode.OK, addPartner.StatusCode);

        // Флаг выставлен → контракт обязан отдавать имя. Нет имени — красный: значит проекция соврала.
        var beforeRemove = await c.GetAsync($"api/v1/journal/records/{recordId}");
        Assert.Equal(HttpStatusCode.OK, beforeRemove.StatusCode);
        var beforeBody = await beforeRemove.Content.ReadAsStringAsync();
        Assert.True(
            beforeBody.Contains(partnerName, StringComparison.Ordinal),
            "XDIARY_PARTNERS_DIRECTORY=1, но имя партнёра отсутствует в ответе журнала — проекция/ответ не отдают имена");

        var remove = await c.PostAsJsonAsync($"api/v1/partners/{partnerId}/remove", new { });
        Assert.Equal(HttpStatusCode.OK, remove.StatusCode);

        var afterRemove = await c.GetAsync($"api/v1/journal/records/{recordId}");
        Assert.Equal(HttpStatusCode.OK, afterRemove.StatusCode);
        var afterBody = await afterRemove.Content.ReadAsStringAsync();

        // История остаётся разрешимой: имя видно ПОСЛЕ мягкого удаления партнёра.
        Assert.Contains(partnerName, afterBody, StringComparison.Ordinal);
    }
}
