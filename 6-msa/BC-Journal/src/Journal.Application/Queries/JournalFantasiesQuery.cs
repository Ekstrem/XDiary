namespace Journal.Application.Queries;

using MediatR;

public sealed record JournalFantasiesQuery(Guid ClientId) : IRequest<IReadOnlyList<string>>;
