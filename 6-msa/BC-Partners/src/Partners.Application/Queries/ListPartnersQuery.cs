namespace Partners.Application.Queries;
using MediatR;
using Partners.InternalContracts;

public sealed record ListPartnersQuery(Guid ClientId) : IRequest<IReadOnlyList<PartnersReadModel>>;
