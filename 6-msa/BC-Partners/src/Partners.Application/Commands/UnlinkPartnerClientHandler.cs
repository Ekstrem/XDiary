namespace Partners.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using MediatR;
using Partners.Domain;
using Partners.Domain.Abstraction;
using XDiary.Contracts;

public sealed class UnlinkPartnerClientHandler : IRequestHandler<UnlinkPartnerClientCommand, AggregateResult<IPartners, IPartnerAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<IPartners, IPartnerAggregate> _provider;
    private readonly IObserver<AggregateResult<IPartners, IPartnerAnemicModel>> _observer;
    public UnlinkPartnerClientHandler(IAggregateProvider<IPartners, IPartnerAggregate> provider, IObserver<AggregateResult<IPartners, IPartnerAnemicModel>> observer) { _provider = provider; _observer = observer; }
    public async Task<AggregateResult<IPartners, IPartnerAnemicModel>> Handle(UnlinkPartnerClientCommand r, CancellationToken ct)
    {
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IPartners, IPartnerAggregate>)_provider).GetAggregateWithCompletionAsync(r.AggregateId, ct);
        ((IObservable<AggregateResult<IPartners, IPartnerAnemicModel>>)aggregate).Subscribe(_observer);
        if (aggregate.Root is null) throw new ResourceNotFoundException("Partner not found.");
        var result = aggregate.UnlinkClient(AggregateCommandFactory.Create("UnlinkClient"));
        await completion;
        return result;
    }
}
