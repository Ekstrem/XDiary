namespace Partners.Application.Queries;
using MediatR;
using Partners.InternalContracts;

public sealed record GetPartnerByIdQuery(Guid AggregateId, Guid ClientId) : IRequest<PartnersReadModel?>;
