namespace Client.Application.Queries;

using MediatR;
using Client.InternalContracts;

public sealed record GetClientByPhoneQuery(string Phone) : IRequest<ClientReadModel?>;
