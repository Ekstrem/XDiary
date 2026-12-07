namespace Catalog.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using MediatR;
using Catalog.Domain;
using Catalog.Domain.Abstraction;

public sealed record RenameCatalogItemCommand(Guid AggregateId, string Name) : IRequest<AggregateResult<ICatalog, ICatalogAnemicModel>>;
