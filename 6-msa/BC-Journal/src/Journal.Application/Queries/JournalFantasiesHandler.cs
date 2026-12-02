namespace Journal.Application.Queries;

using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using Journal.Domain;
using Journal.InternalContracts;
using MediatR;

public sealed class JournalFantasiesHandler : IRequestHandler<JournalFantasiesQuery, IReadOnlyList<string>>, IQueryHandler
{
    private readonly IReadRepository<IJournal, JournalDefaultsReadModel> _defaults;

    public JournalFantasiesHandler(IReadRepository<IJournal, JournalDefaultsReadModel> defaults) => _defaults = defaults;

    public async Task<IReadOnlyList<string>> Handle(JournalFantasiesQuery r, CancellationToken ct)
        => (await _defaults.GetByIdAsync(r.ClientId, ct))?.Fantasies.ToList() ?? new List<string>();
}
