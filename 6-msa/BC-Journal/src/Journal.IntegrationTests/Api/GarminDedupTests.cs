using System.Net;
using Journal.IntegrationTests.Infrastructure;
using Xunit;

namespace Journal.IntegrationTests.Api;

/// <summary>
/// BE-178 шаг 0 (вердикт TL по AR-168): идемпотентность StartFromGarmin — по паре (ClientId, GarminId).
/// Прежний дедуп искал только по GarminId и склеивал записи разных клиентов.
/// </summary>
public sealed class GarminDedupTests : JournalApiTestBase
{
    public GarminDedupTests(JournalApiFixture fixture) : base(fixture) { }

    [Fact]
    public async Task StartFromGarmin_When_SameClientRepeatsSameGarminId_Should_ReuseRecord()
    {
        if (Unavailable) return;
        var owner = Fixture.CreateClient();
        var garminId = $"act-{Guid.NewGuid():N}";

        var first = (await owner.StartFromGarminAsync("2026-10-01T10:00:00Z", 30, garminId)).EnsureOk().Json().RootElement.GetProperty("id").GetGuid();
        Assert.NotNull(await Fixture.WaitForRecordAsync(first));

        var second = (await owner.StartFromGarminAsync("2026-10-01T10:00:00Z", 30, garminId)).EnsureOk().Json().RootElement.GetProperty("id").GetGuid();

        Assert.Equal(first, second);
        Assert.Equal(1, (await owner.GetRecordsAsync()).Json().RootElement.GetArrayLength());
    }

    [Fact]
    public async Task StartFromGarmin_When_TwoClientsShareSameGarminId_Should_NotMergeRecords()
    {
        if (Unavailable) return;
        var first = Fixture.CreateClient();
        var second = Fixture.CreateClient();
        var garminId = $"act-{Guid.NewGuid():N}";

        var firstId = (await first.StartFromGarminAsync("2026-10-02T11:00:00Z", 45, garminId)).EnsureOk().Json().RootElement.GetProperty("id").GetGuid();
        Assert.NotNull(await Fixture.WaitForRecordAsync(firstId));

        var secondId = (await second.StartFromGarminAsync("2026-10-02T11:00:00Z", 45, garminId)).EnsureOk().Json().RootElement.GetProperty("id").GetGuid();

        // До фикса второй клиент получал id записи первого — чужая запись переписывалась.
        Assert.NotEqual(firstId, secondId);
        Assert.Equal(1, (await first.GetRecordsAsync()).Json().RootElement.GetArrayLength());
        Assert.Equal(1, (await second.GetRecordsAsync()).Json().RootElement.GetArrayLength());
        Assert.Equal(firstId, (await first.GetRecordsAsync()).Json().RootElement[0].GetProperty("id").GetGuid());
        Assert.Equal(secondId, (await second.GetRecordsAsync()).Json().RootElement[0].GetProperty("id").GetGuid());
    }
}
