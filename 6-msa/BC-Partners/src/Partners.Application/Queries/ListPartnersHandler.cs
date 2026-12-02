namespace Partners.Application.Queries;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using MediatR;
using Partners.Domain;
using Partners.InternalContracts;

public sealed class ListPartnersHandler : IRequestHandler<ListPartnersQuery, IReadOnlyList<PartnersReadModel>>, IQueryHandler
{
    private readonly IReadRepository<IPartners, PartnersReadModel> _read;
    public ListPartnersHandler(IReadRepository<IPartners, PartnersReadModel> read) => _read = read;
    public async Task<IReadOnlyList<PartnersReadModel>> Handle(ListPartnersQuery r, CancellationToken ct)
        => (await _read.GetAllAsync(new Paging(1, int.MaxValue), ct)).Where(x => x.ClientId == r.ClientId && x.DeletedAt == null).ToList();
}
