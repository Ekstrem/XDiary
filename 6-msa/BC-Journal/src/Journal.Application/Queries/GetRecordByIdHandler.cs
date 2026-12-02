namespace Journal.Application.Queries;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Journal.Domain;
using Journal.InternalContracts;
using MediatR;

public sealed class GetRecordByIdHandler : IRequestHandler<GetRecordByIdQuery, JournalReadModel?>, IQueryHandler
{
    private readonly IReadRepository<IJournal, JournalReadModel> _read;
    private readonly IReadRepository<IJournal, PartnersDirectoryReadModel> _dir;

    public GetRecordByIdHandler(IReadRepository<IJournal, JournalReadModel> read, IReadRepository<IJournal, PartnersDirectoryReadModel> dir)
    {
        _read = read;
        _dir = dir;
    }

    public async Task<JournalReadModel?> Handle(GetRecordByIdQuery r, CancellationToken ct)
    {
        var x = await _read.GetByIdAsync(r.AggregateId, ct);
        if (x is null || x.Deleted) return null; // BE-094: удалённое → 404
        await JournalQueryHelper.ResolveNamesAsync(new[] { x }, _dir, ct);
        return x;
    }
}
