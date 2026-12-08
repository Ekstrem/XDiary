namespace GarminGateway.Application.Queries;

using System.Globalization;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using GarminGateway.Application.Garmin;
using GarminGateway.Domain;
using GarminGateway.InternalContracts;
using MediatR;
using XDiary.Contracts;

/// <summary>BE-178 шаг 4: read-сторона занятий; imported вычисляется через Journal, не хранится.</summary>
public sealed class GetActivitiesHandler : IRequestHandler<GetActivitiesQuery, Activities>, IQueryHandler
{
    private readonly IReadRepository<IGarminGateway, GarminActivityReadModel> _activities;
    private readonly IReadRepository<IGarminGateway, GarminSyncJobReadModel> _jobs;
    private readonly IGarminJournalImportReader _journal;

    public GetActivitiesHandler(
        IReadRepository<IGarminGateway, GarminActivityReadModel> activities,
        IReadRepository<IGarminGateway, GarminSyncJobReadModel> jobs,
        IGarminJournalImportReader journal)
    {
        _activities = activities;
        _jobs = jobs;
        _journal = journal;
    }

    public async Task<Activities> Handle(GetActivitiesQuery request, CancellationToken ct)
    {
        var from = request.From;
        var to = request.To;
        if (from is null || to is null)
        {
            var latest = (await _jobs.GetAllAsync(new Paging(1, int.MaxValue), ct))
                .Where(x => x.ClientId == request.ClientId)
                .OrderByDescending(x => x.StartedAt)
                .FirstOrDefault();
            if (latest is null) return new Activities { Items = Array.Empty<ActivityItem>(), Total = 0 };
            from ??= DateOnly.Parse(latest.From, CultureInfo.InvariantCulture);
            to ??= DateOnly.Parse(latest.To, CultureInfo.InvariantCulture);
        }
        if (from > to) throw new RequestValidationException("from должно быть не позже to.");

        // Один запрос к Journal на страницу. Неуспех не превращается в «всё не импортировано»:
        // исключение уходит на HTTP-границу (502), а не подменяет состояние пользователя.
        var imported = await _journal.GetImportedGarminIdsAsync(request.ClientId, ct);
        var items = (await _activities.GetAllAsync(new Paging(1, int.MaxValue), ct))
            .Where(x => x.ClientId == request.ClientId)
            .Where(x => InWindow(x.StartTimeLocal, from.Value, to.Value))
            .OrderBy(x => x.StartTimeLocal, StringComparer.Ordinal)
            .Select(x => ActivityItem.FromReadModel(x, imported.Contains(x.ActivityId)))
            .OfType<ActivityItem>()
            .ToList();
        return new Activities { Items = items, Total = items.Count };
    }

    private static bool InWindow(string startTimeLocal, DateOnly from, DateOnly to)
    {
        if (startTimeLocal.Length < 10) return false;
        return DateOnly.TryParseExact(startTimeLocal[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && date >= from && date <= to;
    }
}
