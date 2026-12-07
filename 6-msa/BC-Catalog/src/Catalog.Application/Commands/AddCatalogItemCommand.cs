namespace Catalog.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using MediatR;
using Catalog.Domain;
using Catalog.Domain.Abstraction;

public sealed record AddCatalogItemCommand(Guid? Id, string Kind, string Name) : IRequest<AggregateResult<ICatalog, ICatalogAnemicModel>>;
