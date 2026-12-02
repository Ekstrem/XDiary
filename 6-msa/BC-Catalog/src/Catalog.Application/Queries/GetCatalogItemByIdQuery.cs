namespace Catalog.Application.Queries;
using MediatR;
using Catalog.InternalContracts;

public sealed record GetCatalogItemByIdQuery(Guid AggregateId, Guid ClientId) : IRequest<CatalogReadModel?>;
