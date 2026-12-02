namespace Catalog.Application.Queries;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using MediatR;
using Catalog.Domain;
using Catalog.InternalContracts;

public sealed class GetCatalogItemByIdHandler : IRequestHandler<GetCatalogItemByIdQuery, CatalogReadModel?>, IQueryHandler
{
    private readonly IReadRepository<ICatalog, CatalogReadModel> _read;
    public GetCatalogItemByIdHandler(IReadRepository<ICatalog, CatalogReadModel> read) => _read = read;
    public async Task<CatalogReadModel?> Handle(GetCatalogItemByIdQuery r, CancellationToken ct)
    { var x = await _read.GetByIdAsync(r.AggregateId, ct); return x is not null && x.ClientId == r.ClientId && x.DeletedAt is null ? x : null; }
}
