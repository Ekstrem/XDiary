namespace Client.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using MediatR;
using Client.Domain;
using Client.Domain.Abstraction;
using XDiary.Contracts;

public sealed class UpdateProfileHandler : IRequestHandler<UpdateProfileCommand, AggregateResult<IClients, IClientAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<IClients, IClientAggregate> _provider;
    private readonly IObserver<AggregateResult<IClients, IClientAnemicModel>> _observer;
    public UpdateProfileHandler(IAggregateProvider<IClients, IClientAggregate> provider, IObserver<AggregateResult<IClients, IClientAnemicModel>> observer) { _provider = provider; _observer = observer; }
    public async Task<AggregateResult<IClients, IClientAnemicModel>> Handle(UpdateProfileCommand r, CancellationToken ct)
    {
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IClients, IClientAggregate>)_provider).GetAggregateWithCompletionAsync(r.AggregateId, ct);
        ((IObservable<AggregateResult<IClients, IClientAnemicModel>>)aggregate).Subscribe(_observer);
        if (aggregate.Root is null) throw new ResourceNotFoundException("Client not found.");
        var result = aggregate.UpdateProfile(r.DisplayName, r.Gender, r.PhotoUrl, AggregateCommandFactory.Create("UpdateProfile"));
        await completion;
        return result;
    }
}
