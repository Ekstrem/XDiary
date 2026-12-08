namespace GarminGateway.Application.Commands;
using GarminGateway.Application;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns.Repository;
using MediatR;
using GarminGateway.Domain;
using GarminGateway.Domain.Abstraction;
using GarminGateway.Domain.Implementation;
using GarminGateway.InternalContracts;
using XDiary.Contracts;

public sealed class ConnectHandler : IRequestHandler<ConnectCommand, AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<IGarminGateway, IGarminGatewayAggregate> _provider;
    private readonly IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> _observer;
    private readonly IActorProvider _actor;
    private readonly IReadRepository<IGarminGateway, GarminSyncReadModel> _read;
    public ConnectHandler(IAggregateProvider<IGarminGateway, IGarminGatewayAggregate> provider, IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> observer, IActorProvider actor, IReadRepository<IGarminGateway, GarminSyncReadModel> read) { _provider = provider; _observer = observer; _actor = actor; _read = read; }
    public async Task<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> Handle(ConnectCommand r, CancellationToken ct)
    {
        var all = await _read.GetAllAsync(new Paging(1, int.MaxValue), ct);
        var existing = all.FirstOrDefault(x => x.ClientId == _actor.ClientId && x.SourceId == "garmin");
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IGarminGateway, IGarminGatewayAggregate>)_provider).GetAggregateWithCompletionAsync(existing?.Id ?? Guid.NewGuid(), ct);
        ((IObservable<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>)aggregate).Subscribe(_observer);
        // BE-142 follow-up (@TL 20:18): в DTO только apiKey — oauthToken сервер
        // добывает сам по Personal API Key (POST /personalapitoken-service/…/token,
        // Authorization: ApiKey <ключ>, README:96-119). До реального вызова Garmin API
        // кладём служебный заглушечный маркер; персональных данных пользователя в нём нет.
        var creds = r.Credentials is null
            ? null!
            : Credentials.CreateInstance(r.Credentials.ApiKey, "server-acquired", r.Credentials.TokenExpiry ?? "");
        var result = aggregate.Connect(_actor.ClientId, creds, AggregateCommandFactory.Create("Connect"));
        await completion;
        return result;
    }
}
public sealed class SyncHandler : IRequestHandler<SyncCommand, AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<IGarminGateway, IGarminGatewayAggregate> _provider;
    private readonly IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> _observer;
    private readonly IActorProvider _actor;
    private readonly IReadRepository<IGarminGateway, GarminSyncReadModel> _read;
    public SyncHandler(IAggregateProvider<IGarminGateway, IGarminGatewayAggregate> provider, IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> observer, IActorProvider actor, IReadRepository<IGarminGateway, GarminSyncReadModel> read) { _provider = provider; _observer = observer; _actor = actor; _read = read; }
    public async Task<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> Handle(SyncCommand r, CancellationToken ct)
    {
        var all = await _read.GetAllAsync(new Paging(1, int.MaxValue), ct);
        var existing = all.FirstOrDefault(x => x.ClientId == _actor.ClientId && x.SourceId == "garmin");
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IGarminGateway, IGarminGatewayAggregate>)_provider).GetAggregateWithCompletionAsync(existing?.Id ?? Guid.NewGuid(), ct);
        ((IObservable<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>)aggregate).Subscribe(_observer);
        var cfg = r.Config is null ? null! : SyncConfig.CreateInstance(r.Config.Metrics, r.Config.WindowDays);
        var result = aggregate.Sync(cfg, AggregateCommandFactory.Create("Sync"));
        // BE-178: троттлинг — до события и до обращения к Garmin. Доменный валидатор вернул rate_limited;
        // публикуемого события нет (BusAdapter завершит команду без публикации), поэтому ответ клиенту —
        // типизированная ошибка Application → 429 + Retry-After (контракт 07 §5).
        if (result.ErrorMessage() == "rate_limited")
        {
            // Срок до повтора считает домен (агрегат знает своё состояние и правило троттлинга).
            var remaining = aggregate.SyncRetryAfterSeconds;
            throw new RateLimitExceededException(
                $"Синхронизация Garmin запускается не чаще одного раза в {aggregate.SyncMinIntervalSeconds / 60} минут.",
                remaining > 0 ? remaining : aggregate.SyncMinIntervalSeconds);
        }
        await completion;
        return result;
    }
}
public sealed class FetchActivitiesHandler : IRequestHandler<FetchActivitiesCommand, AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<IGarminGateway, IGarminGatewayAggregate> _provider;
    private readonly IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> _observer;
    private readonly IActorProvider _actor;
    private readonly IReadRepository<IGarminGateway, GarminSyncReadModel> _read;
    public FetchActivitiesHandler(IAggregateProvider<IGarminGateway, IGarminGatewayAggregate> provider, IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> observer, IActorProvider actor, IReadRepository<IGarminGateway, GarminSyncReadModel> read) { _provider = provider; _observer = observer; _actor = actor; _read = read; }
    public async Task<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> Handle(FetchActivitiesCommand r, CancellationToken ct)
    {
        var all = await _read.GetAllAsync(new Paging(1, int.MaxValue), ct);
        var existing = all.FirstOrDefault(x => x.ClientId == _actor.ClientId && x.SourceId == "garmin");
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IGarminGateway, IGarminGatewayAggregate>)_provider).GetAggregateWithCompletionAsync(existing?.Id ?? Guid.NewGuid(), ct);
        ((IObservable<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>)aggregate).Subscribe(_observer);
        var result = aggregate.FetchActivities(AggregateCommandFactory.Create("FetchActivities"));
        await completion;
        return result;
    }
}
