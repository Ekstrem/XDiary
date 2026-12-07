namespace Journal.Application.Queries;

using Journal.InternalContracts;
using MediatR;

public sealed record GetRecordByIdQuery(Guid AggregateId) : IRequest<JournalReadModel?>;
