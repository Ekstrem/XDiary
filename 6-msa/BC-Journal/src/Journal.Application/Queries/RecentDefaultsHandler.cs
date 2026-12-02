namespace Journal.Application.Queries;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Journal.Domain;
using Journal.InternalContracts;
using MediatR;

public sealed class RecentDefaultsHandler : IRequestHandler<RecentDefaultsQuery, RecentDefaultsView?>, IQueryHandler
{
    private readonly IReadRepository<IJournal, JournalReadModel> _read;
    private readonly IReadRepository<IJournal, PartnersDirectoryReadModel> _dir;

    public RecentDefaultsHandler(IReadRepository<IJournal, JournalReadModel> read, IReadRepository<IJournal, PartnersDirectoryReadModel> dir)
    {
        _read = read;
        _dir = dir;
    }

    public async Task<RecentDefaultsView?> Handle(RecentDefaultsQuery r, CancellationToken ct)
    {
        var all = await _read.GetAllAsync(new Paging(1, int.MaxValue), ct);
        var last = all.Where(x => x.ClientId == r.ClientId)
            .OrderByDescending(x => x.StartedAt)
            .FirstOrDefault();
        if (last is null) return null;

        // TE-102 (@DO): имя lastPartner резолвим из partners_directory, а не отдаём id.
        string? lastPartnerName = null;
        if (last.Partners.Count > 0 && Guid.TryParse(last.Partners[0], out var pid))
        {
            var directory = await _dir.GetAllAsync(new Paging(1, int.MaxValue), ct);
            // BE-099: фильтр `DeletedAt is null` здесь ОСТАВЛЕН — «последние партнёры» для новой записи.
            lastPartnerName = directory.Where(x => x.DeletedAt is null && x.PartnerId == pid)
                .Select(x => x.Name)
                .FirstOrDefault();
        }

        return new RecentDefaultsView
        {
            LastPartner = last.Partners.Count > 0 ? new PartnerRef { Id = last.Partners[0], Name = lastPartnerName ?? last.Partners[0] } : null,
            LastPlace = string.IsNullOrWhiteSpace(last.Place) ? null : last.Place,
            LastPositions = last.Positions.ToList(),
            LastTags = last.Tags.ToList(),
            LastContraceptives = last.Contraceptives.ToList(),
            LastFantasies = last.Fantasies.ToList(),
        };
    }
}
