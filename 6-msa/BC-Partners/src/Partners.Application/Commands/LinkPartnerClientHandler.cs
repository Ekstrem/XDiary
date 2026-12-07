namespace Partners.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using MediatR;
using Partners.Domain;
using Partners.Domain.Abstraction;
using XDiary.Contracts;

public sealed class LinkPartnerClientHandler : IRequestHandler<LinkPartnerClientCommand, AggregateResult<IPartners, IPartnerAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<IPartners, IPartnerAggregate> _provider;
    private readonly IObserver<AggregateResult<IPartners, IPartnerAnemicModel>> _observer;
    private readonly IActorProvider _actor;
    public LinkPartnerClientHandler(IAggregateProvider<IPartners, IPartnerAggregate> provider, IObserver<AggregateResult<IPartners, IPartnerAnemicModel>> observer, IActorProvider actor) { _provider = provider; _observer = observer; _actor = actor; }
    public async Task<AggregateResult<IPartners, IPartnerAnemicModel>> Handle(LinkPartnerClientCommand r, CancellationToken ct)
    {
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IPartners, IPartnerAggregate>)_provider).GetAggregateWithCompletionAsync(r.AggregateId, ct);
        ((IObservable<AggregateResult<IPartners, IPartnerAnemicModel>>)aggregate).Subscribe(_observer);
        if (aggregate.Root is null) throw new ResourceNotFoundException("Partner not found.");
        var result = aggregate.LinkClient(_actor.ClientId, AggregateCommandFactory.Create("LinkClient"));
        await completion;
        return result;
    }
}
