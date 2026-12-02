namespace Catalog.Application.Queries;
using MediatR;
using Catalog.InternalContracts;

public sealed record ListCatalogItemsQuery(Guid ClientId) : IRequest<IReadOnlyList<CatalogReadModel>>;
