namespace Catalog.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using MediatR;
using Catalog.Domain;
using Catalog.Domain.Abstraction;

public sealed record RestoreCatalogItemCommand(Guid AggregateId) : IRequest<AggregateResult<ICatalog, ICatalogAnemicModel>>;
