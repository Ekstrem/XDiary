namespace Journal.Application.Queries;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Journal.Domain;
using Journal.InternalContracts;
using MediatR;

public sealed class ListRecordsHandler : IRequestHandler<ListRecordsQuery, IReadOnlyList<JournalReadModel>>, IQueryHandler
{
    private readonly IReadRepository<IJournal, JournalReadModel> _read;
    private readonly IReadRepository<IJournal, PartnersDirectoryReadModel> _dir;

    public ListRecordsHandler(IReadRepository<IJournal, JournalReadModel> read, IReadRepository<IJournal, PartnersDirectoryReadModel> dir)
    {
        _read = read;
        _dir = dir;
    }

    public async Task<IReadOnlyList<JournalReadModel>> Handle(ListRecordsQuery r, CancellationToken ct)
    {
        var all = await _read.GetAllAsync(new Paging(1, int.MaxValue), ct);
        IEnumerable<JournalReadModel> q = all.Where(x => x.ClientId == r.ClientId && !x.Deleted); // BE-094: список без удалённых
        if (r.Offset is > 0) q = q.Skip(r.Offset.Value);
        if (r.Limit is > 0) q = q.Take(r.Limit.Value);
        var result = q.ToList();
        await JournalQueryHelper.ResolveNamesAsync(result, _dir, ct);
        return result;
    }
}
