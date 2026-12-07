namespace Client.Application.Queries;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using MediatR;
using Client.Domain;
using Client.InternalContracts;

public sealed class ListClientsHandler : IRequestHandler<ListClientsQuery, IReadOnlyList<ClientReadModel>>, IQueryHandler
{
    private readonly IReadRepository<IClients, ClientReadModel> _read;
    public ListClientsHandler(IReadRepository<IClients, ClientReadModel> read) => _read = read;
    public async Task<IReadOnlyList<ClientReadModel>> Handle(ListClientsQuery r, CancellationToken ct)
        => (await _read.GetAllAsync(new Paging(1, int.MaxValue), ct)).ToList();
}
