namespace Client.Application.Queries;

using MediatR;
using Client.InternalContracts;

public sealed record ListClientsQuery : IRequest<IReadOnlyList<ClientReadModel>>;
