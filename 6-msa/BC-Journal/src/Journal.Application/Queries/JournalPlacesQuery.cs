namespace Journal.Application.Queries;

using MediatR;

public sealed record JournalPlacesQuery(Guid ClientId) : IRequest<IReadOnlyList<string>>;
