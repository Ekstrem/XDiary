namespace Catalog.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using MediatR;
using Catalog.Domain;
using Catalog.Domain.Abstraction;

public sealed record UpdateCatalogItemDetailsCommand(Guid AggregateId, string Photo, string Notes, string Brand, string FantasyPartner) : IRequest<AggregateResult<ICatalog, ICatalogAnemicModel>>;
