namespace Catalog.Application.Queries;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using MediatR;
using Catalog.Domain;
using Catalog.InternalContracts;

public sealed class ListCatalogItemsHandler : IRequestHandler<ListCatalogItemsQuery, IReadOnlyList<CatalogReadModel>>, IQueryHandler
{
    private readonly IReadRepository<ICatalog, CatalogReadModel> _read;
    public ListCatalogItemsHandler(IReadRepository<ICatalog, CatalogReadModel> read) => _read = read;
    public async Task<IReadOnlyList<CatalogReadModel>> Handle(ListCatalogItemsQuery r, CancellationToken ct)
        => (await _read.GetAllAsync(new Paging(1, int.MaxValue), ct)).Where(x => x.ClientId == r.ClientId && x.DeletedAt is null).OrderBy(x => x.Kind).ThenBy(x => x.Name).ToList();
}
