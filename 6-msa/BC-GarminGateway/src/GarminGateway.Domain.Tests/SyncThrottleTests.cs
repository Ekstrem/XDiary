using DigiTFactory.Libraries.SeedWorks.Result;
using GarminGateway.Domain.Abstraction;
using GarminGateway.Domain.Implementation;
using GarminGateway.Domain.Specifications;
using XDiary.Contracts;
using Xunit;

namespace GarminGateway.Domain.Tests;

/// <summary>
/// BE-178 шаг 1 (AR-168, DR 313411db): троттлинг Sync в агрегате и курсор LastSync.
/// Правило: не более одного запуска Sync в 300 с на клиента; порядок 429 → 400 → Garmin.
/// </summary>
public class SyncThrottleTests
{
    private const string FutureExpiry = "2999-01-01T00:00:00+00:00";

    private static IGarminGatewayAnemicModel Connected()
        => Aggregate.CreateInstance(new AnemicModel())
            .Connect(Guid.NewGuid(), Credentials.CreateInstance("key", "token", FutureExpiry), AggregateTestCommand.Create("Connect")).Model();

    private static ISyncConfig Config() => SyncConfig.CreateInstance(new[] { "hr" }, 30);

    // ---- первый запуск не троттлится ----

    [Fact]
    public void Sync_WhenNeverStartedBefore_ShouldSucceed()
    {
        var r = Aggregate.CreateInstance(Connected()).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.Equal(DomainOperationResultEnum.Success, r.Result);
    }

    [Fact]
    public void Sync_WhenLastSyncStartedAtIsEmpty_ShouldHaveZeroRetryAfter()
    {
        var aggregate = Aggregate.CreateInstance(Connected());

        Assert.Equal(0, aggregate.SyncRetryAfterSeconds);
    }

    // ---- повторный запуск в пределах интервала → rate_limited ----

    [Fact]
    public void Sync_WhenCalledTwiceWithinInterval_ShouldReturnRateLimited()
    {
        var first = Aggregate.CreateInstance(Connected()).Sync(Config(), AggregateTestCommand.Create("Sync"));
        Assert.Equal(DomainOperationResultEnum.Success, first.Result);

        var second = Aggregate.CreateInstance(first.Model()).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.Equal(DomainOperationResultEnum.Exception, second.Result);
        Assert.Equal("rate_limited", second.ErrorMessage());
    }

    [Fact]
    public void Sync_WhenThrottled_ShouldNotProducePublishableEvent()
    {
        // Троттлинг срабатывает ДО обращения к Garmin и до события: публикуемого события нет.
        var first = Aggregate.CreateInstance(Connected()).Sync(Config(), AggregateTestCommand.Create("Sync"));
        var second = Aggregate.CreateInstance(first.Model()).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.False(second is IPublishableAggregateResult<GarminGateway.Domain.IGarminGateway, IGarminGatewayAnemicModel>);
        Assert.Throws<InvalidOperationException>(() => second.Event);
    }

    [Fact]
    public void Sync_WhenThrottled_ShouldReportRetryAfterWithinInterval()
    {
        var first = Aggregate.CreateInstance(Connected()).Sync(Config(), AggregateTestCommand.Create("Sync"));
        var aggregate = Aggregate.CreateInstance(first.Model());

        var retryAfter = aggregate.SyncRetryAfterSeconds;

        Assert.InRange(retryAfter, 1, SyncThrottleValidator.MinIntervalSeconds);
        Assert.Equal(SyncThrottleValidator.MinIntervalSeconds, aggregate.SyncMinIntervalSeconds);
    }

    // ---- интервал истёк → снова можно ----

    [Fact]
    public void Sync_WhenIntervalElapsed_ShouldSucceed()
    {
        var connected = Connected();
        var expired = connected is AnemicModel model
            ? model with { LastSyncStartedAt = DateTimeOffset.UtcNow.AddSeconds(-(SyncThrottleValidator.MinIntervalSeconds + 1)).ToString("o") }
            : connected;
        Assert.Equal(0, Aggregate.CreateInstance(expired).SyncRetryAfterSeconds);

        var r = Aggregate.CreateInstance(expired).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.Equal(DomainOperationResultEnum.Success, r.Result);
    }

    // ---- что именно пишет Sync ----

    [Fact]
    public void Sync_WhenStarted_ShouldRecordLastSyncStartedAt()
    {
        var r = Aggregate.CreateInstance(Connected()).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.True(DateTimeOffset.TryParse(r.Model().LastSyncStartedAt, out var started));
        Assert.InRange(DateTimeOffset.UtcNow - started, TimeSpan.Zero, TimeSpan.FromMinutes(1));
        // Состояние проходит через GetValueObjects — иначе потеряется при replay.
        Assert.Contains(r.Model().GetValueObjects(), kv => kv.Key == "LastSyncStartedAt");
    }

    [Fact]
    public void Sync_WhenStarted_ShouldNotMoveLastSyncCursor()
    {
        // AR-168: LastSync — курсор инкремента, двигается только по завершении успешного задания (шаг 3).
        // Раньше Sync писал его при запуске: упавший синк сдвигал курсор и окно пропускалось.
        var r = Aggregate.CreateInstance(Connected()).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.Equal(string.Empty, r.Model().LastSync);
    }

    [Fact]
    public void FetchActivities_WhenCalled_ShouldNotMoveLastSyncCursor()
    {
        // Deprecated-путь был вторым способом сдвинуть курсор в обход защиты — закрыт.
        var r = Aggregate.CreateInstance(Connected()).FetchActivities(AggregateTestCommand.Create("FetchActivities"));

        Assert.Equal(DomainOperationResultEnum.Success, r.Result);
        Assert.Equal(string.Empty, r.Model().LastSync);
    }

    // ---- порядок проверок: 429 → 400 → Garmin ----

    [Fact]
    public void SyncThrottleValidator_WhenThrottledAndTokenExpired_ShouldReportRateLimitedFirst()
    {
        // Одновременно: и троттлинг, и истёкший токен. Клиент должен увидеть 429, а не 400.
        // Состояние строим в два шага: запускаем Sync с действующим токеном (троттлинг включается),
        // затем «истекаем» токен — иначе первый Sync не пройдёт и троттлинга не будет.
        var connected = Connected();
        var started = Aggregate.CreateInstance(connected).Sync(Config(), AggregateTestCommand.Create("Sync"));
        Assert.Equal(DomainOperationResultEnum.Success, started.Result);
        var throttledAndExpired = (started.Model() is AnemicModel m)
            ? m with { Credentials = Credentials.CreateInstance("key", "token", "2000-01-01T00:00:00+00:00") }
            : started.Model();

        var throttled = Aggregate.CreateInstance(throttledAndExpired).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.Equal("rate_limited", throttled.ErrorMessage());
    }

    [Fact]
    public void Sync_WhenNotConnectedAndNeverStarted_ShouldReportNotConnected()
    {
        // Контроль порядка с другой стороны: без троттлинга причина — not_connected, не rate_limited.
        var r = Aggregate.CreateInstance(new AnemicModel()).Sync(Config(), AggregateTestCommand.Create("Sync"));

        Assert.Equal("not_connected", r.ErrorMessage());
    }
}
