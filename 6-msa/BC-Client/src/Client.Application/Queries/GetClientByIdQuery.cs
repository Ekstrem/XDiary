namespace Client.Application.Queries;

using MediatR;
using Client.InternalContracts;

public sealed record GetClientByIdQuery(Guid AggregateId) : IRequest<ClientReadModel?>;
