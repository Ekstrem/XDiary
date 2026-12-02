namespace Client.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using MediatR;
using Client.Domain;
using Client.Domain.Abstraction;
using Client.InternalContracts;
using XDiary.Contracts;

public sealed class VerifyClientOtpHandler : IRequestHandler<VerifyClientOtpCommand, AggregateResult<IClients, IClientAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<IClients, IClientAggregate> _provider;
    private readonly IObserver<AggregateResult<IClients, IClientAnemicModel>> _observer;
    private readonly IReadRepository<IClients, ClientReadModel> _read;
    private readonly IReadModelStore<IClients, ClientReadModel> _readStore;
    public VerifyClientOtpHandler(IAggregateProvider<IClients, IClientAggregate> provider, IObserver<AggregateResult<IClients, IClientAnemicModel>> observer, IReadRepository<IClients, ClientReadModel> read, IReadModelStore<IClients, ClientReadModel> readStore) { _provider = provider; _observer = observer; _read = read; _readStore = readStore; }
    public async Task<AggregateResult<IClients, IClientAnemicModel>> Handle(VerifyClientOtpCommand r, CancellationToken ct)
    {
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IClients, IClientAggregate>)_provider).GetAggregateWithCompletionAsync(r.AggregateId, ct);
        ((IObservable<AggregateResult<IClients, IClientAnemicModel>>)aggregate).Subscribe(_observer);
        if (aggregate.Root is null) throw new ResourceNotFoundException("Client not found.");
        var res = aggregate.VerifyOtp(r.Code, AggregateCommandFactory.Create("VerifyOtp"));
        if (!res.IsSuccess()) { aggregate.RecordFailedAttempt(AggregateCommandFactory.Create("RecordFailedAttempt")); await completion; return res; }
        // BE-134 follow-up (@FE 05:52): diff библиотеки кладёт в ChangedValueObjects только одно изменение
        // (не Verified) — явно проставляем Verified в read-модель, иначе /me даёт verified=false.
        var existing = await _read.GetByIdAsync(r.AggregateId, ct);
        if (existing is not null) { existing.Verified = true; await _readStore.UpsertAsync(existing); }
        await completion;
        return res;
    }
}
