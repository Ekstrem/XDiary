namespace Journal.Application.Queries;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Journal.Domain;
using Journal.InternalContracts;
using MediatR;

public sealed class JournalPlacesHandler : IRequestHandler<JournalPlacesQuery, IReadOnlyList<string>>, IQueryHandler
{
    private readonly IReadRepository<IJournal, JournalDefaultsReadModel> _defaults;

    public JournalPlacesHandler(IReadRepository<IJournal, JournalDefaultsReadModel> defaults) => _defaults = defaults;

    public async Task<IReadOnlyList<string>> Handle(JournalPlacesQuery r, CancellationToken ct)
        => (await _defaults.GetByIdAsync(r.ClientId, ct))?.Places.ToList() ?? new List<string>();
}
