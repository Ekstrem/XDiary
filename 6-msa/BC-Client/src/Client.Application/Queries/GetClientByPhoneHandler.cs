namespace Client.Application.Queries;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using MediatR;
using Client.Domain;
using Client.InternalContracts;

public sealed class GetClientByPhoneHandler : IRequestHandler<GetClientByPhoneQuery, ClientReadModel?>, IQueryHandler
{
    private readonly IReadRepository<IClients, ClientReadModel> _read;
    public GetClientByPhoneHandler(IReadRepository<IClients, ClientReadModel> read) => _read = read;
    public async Task<ClientReadModel?> Handle(GetClientByPhoneQuery r, CancellationToken ct)
        => (await _read.GetAllAsync(new Paging(1, int.MaxValue), ct)).FirstOrDefault(x => x.Phone == r.Phone);
}
