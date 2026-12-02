using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using DigiTFactory.Libraries.Testing;
using Journal.Api.Events;
using Journal.Domain;
using Journal.IntegrationTests.Api;
using Journal.IntegrationTests.Infrastructure;
using Journal.InternalContracts;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Journal.IntegrationTests.Projections;

/// <summary>
/// QG-707 (BE-161, пилот анализаторов DTF): поведенческие проверки проекций через библиотечный
/// <c>ProjectionCoverage</c> (DigiTFactory.Libraries.Testing 0.3.0) — rebuild == incremental на
/// реальном хранилище и идемпотентность повторной доставки. Свои проверки BE-151
/// (<see cref="RebuildProjectionTests"/>, <see cref="ProjectionIdempotencyTests"/>) остаются;
/// здесь — те же сценарии, прогнанные через канон DTF, чтобы presence-анализатор QG707 видел вызовы.
/// </summary>
public sealed class ProjectionCoverageTests : JournalApiTestBase
{
    public ProjectionCoverageTests(JournalApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task VerifyRebuildEquivalence_When_ReadStoreClearedAndRebuilt_Should_MatchIncrementalState()
    {
        if (Unavailable) return;
        var c = Fixture.CreateClient();
        var first = (await c.StartManualAsync()).EnsureOk().Json().RootElement.GetProperty("id").GetGuid();
        (await c.SpecifyPlaceAsync(first, "Coverage дом")).EnsureOk("first/place");
        (await c.AddAccessoriesAsync(first, Array.Empty<string>(), Array.Empty<string>(), new[] { "Coverage фантазия" }, Array.Empty<string>())).EnsureOk("first/accessories");
        (await c.SpecifyWhenAsync(first, "2026-10-29T21:00")).EnsureOk("first/when");
        (await c.CompleteAsync(first)).EnsureOk("first/complete");

        var second = (await c.StartManualAsync()).EnsureOk("second/start").Json().RootElement.GetProperty("id").GetGuid();
        (await c.SpecifyWhenAsync(second, "2026-10-30T21:00")).EnsureOk("second/when");
        (await c.CompleteAsync(second)).EnsureOk("second/complete");
        (await c.DeleteAsync(second)).EnsureOk("second/delete");

        // Ждём ПОЛНОЕ ожидаемое живое состояние: записи (Place первой, Deleted второй) И регистр defaults
        // (Fantasies + Places). Пока lived-проекция не сошлась, снимок брать нельзя (BE-166: lost update).
        Assert.True(await Fixture.WaitForAsync(async () =>
        {
            var own = Own(await Fixture.AllRecordsAsync(), first, second);
            var d = await Fixture.ReadDefaultsAsync(c.ClientId);
            return own.Count == 2 && own.Any(r => r.Id == first && r.Place == "Coverage дом") && own.Any(r => r.Id == second && r.Deleted)
                && d?.Fantasies.Contains("Coverage фантазия") == true && d.Places.Contains("Coverage дом");
        }, timeoutMs: 15000), "живая проекция не сошлась к ожидаемому состоянию за 15 с");

        // incremental — состояние, которое накопили живые подписки проекции (после полного ожидаемого состояния выше).
        var incremental = Snapshot(Own(await Fixture.AllRecordsAsync(), first, second), await Fixture.ReadDefaultsAsync(c.ClientId));
        await Fixture.ClearReadStoreAsync();
        Assert.Empty(await Fixture.AllRecordsAsync());

        using var scope = Fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IRebuildService<IJournal>>().RebuildAsync();

        // rebuild — то же состояние из Event Store; сравнение каноном DTF
        var rebuilt = Snapshot(Own(await Fixture.AllRecordsAsync(), first, second), await Fixture.ReadDefaultsAsync(c.ClientId));
        await ProjectionCoverage.VerifyRebuildEquivalence(
            () => Task.FromResult(incremental),
            () => Task.FromResult(rebuilt),
            (a, b) => a.Equals(b));
    }

    [Fact]
    public async Task VerifyIdempotency_When_SameEventDeliveredTwice_Should_NotChangeReadModel()
    {
        var id = Guid.NewGuid();
        var e = ProjectionIdempotencyTests.PlaceEvent(id, "дом", 100);
        var (handler, records, _) = ProjectionIdempotencyTests.CreateHandler();

        await handler.HandleAsync(e);
        var afterFirst = State(records, id);

        await handler.HandleAsync(e);
        var afterSecond = State(records, id);

        await ProjectionCoverage.VerifyIdempotency(
            () => Task.FromResult(afterFirst),
            () => Task.FromResult(afterSecond));
        Assert.Equal(1, records.Upserts);
    }

    private static string State(ProjectionIdempotencyTests.FakeReadStore<JournalReadModel> records, Guid id)
        => records.Items.TryGetValue(id, out var m) ? System.Text.Json.JsonSerializer.Serialize(m) : "<none>";

    private static IReadOnlyList<JournalReadModel> Own(IReadOnlyList<JournalReadModel> all, params Guid[] ids)
        => all.Where(r => ids.Contains(r.Id)).ToList();

    /// <summary>Детерминированный снимок: записи и регистры, отсортированные по Id — порядок выдачи хранилищем не часть контракта.</summary>
    private static string Snapshot(IReadOnlyList<JournalReadModel> records, JournalDefaultsReadModel? defaults)
    {
        var ordered = records.OrderBy(r => r.Id).Select(r => System.Text.Json.JsonSerializer.Serialize(r));
        return string.Join("\n", ordered) + "\n--defaults--\n" + (defaults is null ? "<none>" : System.Text.Json.JsonSerializer.Serialize(defaults));
    }
}
