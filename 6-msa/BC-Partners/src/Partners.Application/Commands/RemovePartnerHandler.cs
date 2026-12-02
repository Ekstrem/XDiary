namespace Partners.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using MediatR;
using Partners.Domain;
using Partners.Domain.Abstraction;
using XDiary.Contracts;

public sealed class RemovePartnerHandler : IRequestHandler<RemovePartnerCommand, AggregateResult<IPartners, IPartnerAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<IPartners, IPartnerAggregate> _provider;
    private readonly IObserver<AggregateResult<IPartners, IPartnerAnemicModel>> _observer;
    public RemovePartnerHandler(IAggregateProvider<IPartners, IPartnerAggregate> provider, IObserver<AggregateResult<IPartners, IPartnerAnemicModel>> observer) { _provider = provider; _observer = observer; }
    public async Task<AggregateResult<IPartners, IPartnerAnemicModel>> Handle(RemovePartnerCommand r, CancellationToken ct)
    {
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IPartners, IPartnerAggregate>)_provider).GetAggregateWithCompletionAsync(r.AggregateId, ct);
        ((IObservable<AggregateResult<IPartners, IPartnerAnemicModel>>)aggregate).Subscribe(_observer);
        if (aggregate.Root is null) throw new ResourceNotFoundException("Partner not found.");
        var result = aggregate.Remove(AggregateCommandFactory.Create("Remove"));
        await completion;
        return result;
    }
}
