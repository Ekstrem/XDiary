namespace GarminGateway.Application.Queries;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using MediatR;
using GarminGateway.Domain;
using GarminGateway.InternalContracts;

public sealed record GetSyncStateQuery(Guid ClientId) : IRequest<GarminSyncStateResult?>;

public sealed class GetSyncStateHandler : IRequestHandler<GetSyncStateQuery, GarminSyncStateResult?>, IQueryHandler
{
    private readonly IReadRepository<IGarminGateway, GarminSyncReadModel> _read;
    private readonly IReadRepository<IGarminGateway, GarminSyncJobReadModel> _jobs;

    public GetSyncStateHandler(
        IReadRepository<IGarminGateway, GarminSyncReadModel> read,
        IReadRepository<IGarminGateway, GarminSyncJobReadModel> jobs)
    {
        _read = read;
        _jobs = jobs;
    }

    public async Task<GarminSyncStateResult?> Handle(GetSyncStateQuery request, CancellationToken ct)
    {
        var sync = (await _read.GetAllAsync(new Paging(1, int.MaxValue), ct))
            .FirstOrDefault(x => x.ClientId == request.ClientId && x.SourceId == "garmin");
        if (sync is null) return null;
        var job = (await _jobs.GetAllAsync(new Paging(1, int.MaxValue), ct))
            .Where(x => x.ClientId == request.ClientId)
            .OrderByDescending(x => x.StartedAt)
            .FirstOrDefault();
        return new GarminSyncStateResult(sync, job);
    }
}
