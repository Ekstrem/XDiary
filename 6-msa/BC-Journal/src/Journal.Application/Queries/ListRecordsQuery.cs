namespace Journal.Application.Queries;

using Journal.InternalContracts;
using MediatR;

public sealed record ListRecordsQuery(Guid ClientId, int? Limit = null, int? Offset = null) : IRequest<IReadOnlyList<JournalReadModel>>;
