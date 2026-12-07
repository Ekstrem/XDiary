namespace Client.Application.Commands;

using MediatR;

public sealed record RegisterClientCommand(string Phone) : IRequest<RegisterClientResult>;
