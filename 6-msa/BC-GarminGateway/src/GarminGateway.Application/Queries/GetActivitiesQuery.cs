namespace GarminGateway.Application.Queries;

using MediatR;

public sealed record GetActivitiesQuery(Guid ClientId, DateOnly? From, DateOnly? To) : IRequest<Activities>;
