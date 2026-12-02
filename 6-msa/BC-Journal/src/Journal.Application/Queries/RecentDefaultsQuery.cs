namespace Journal.Application.Queries;

using Journal.InternalContracts;
using MediatR;

public sealed record RecentDefaultsQuery(Guid ClientId) : IRequest<RecentDefaultsView?>;
