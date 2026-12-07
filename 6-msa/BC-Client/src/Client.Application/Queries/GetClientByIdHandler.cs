namespace Client.Application.Queries;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using MediatR;
using Client.Domain;
using Client.InternalContracts;

public sealed class GetClientByIdHandler : IRequestHandler<GetClientByIdQuery, ClientReadModel?>, IQueryHandler
{
    private readonly IReadRepository<IClients, ClientReadModel> _read;
    public GetClientByIdHandler(IReadRepository<IClients, ClientReadModel> read) => _read = read;
    public Task<ClientReadModel?> Handle(GetClientByIdQuery r, CancellationToken ct) => _read.GetByIdAsync(r.AggregateId, ct);
}
