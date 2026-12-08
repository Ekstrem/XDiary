namespace GarminGateway.Application.Commands;
using GarminGateway.Application;
using GarminGateway.Application.Garmin;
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
        // completion = durable ES, не MV. Не возвращаем Connect до появления маппинга clientId→aggregateId,
        // иначе немедленный Sync может создать пустой агрегат и получить not_connected.
        if (result.IsSuccess())
        {
            for (var attempt = 0; attempt < 200; attempt++)
            {
                var projected = await _read.GetAllAsync(new Paging(1, int.MaxValue), ct);
                if (projected.Any(x => x.ClientId == _actor.ClientId && x.SourceId == "garmin")) break;
                await Task.Delay(TimeSpan.FromMilliseconds(25), ct);
            }
        }
        return result;
    }
}
public sealed class SyncHandler : IRequestHandler<SyncCommand, AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<IGarminGateway, IGarminGatewayAggregate> _provider;
    private readonly IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> _observer;
    private readonly IActorProvider _actor;
    private readonly IReadRepository<IGarminGateway, GarminSyncReadModel> _read;
    private readonly IGarminSyncJobStore _jobs;
    public SyncHandler(IAggregateProvider<IGarminGateway, IGarminGatewayAggregate> provider, IObserver<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> observer, IActorProvider actor, IReadRepository<IGarminGateway, GarminSyncReadModel> read, IGarminSyncJobStore jobs) { _provider = provider; _observer = observer; _actor = actor; _read = read; _jobs = jobs; }
    public async Task<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>> Handle(SyncCommand r, CancellationToken ct)
    {
        // Валидатор видит только уже сохранённое состояние. Advisory lock сериализует load→validate→publish
        // между конкурентными HTTP-запросами и репликами; занятой клиент получает 429 до Garmin.
        await using var clientLock = await _jobs.TryAcquireClientLockAsync(_actor.ClientId, ct);
        if (clientLock is null)
            throw new RateLimitExceededException("Синхронизация Garmin уже выполняется.", 30);
        var all = await _read.GetAllAsync(new Paging(1, int.MaxValue), ct);
        var existing = all.FirstOrDefault(x => x.ClientId == _actor.ClientId && x.SourceId == "garmin");
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<IGarminGateway, IGarminGatewayAggregate>)_provider).GetAggregateWithCompletionAsync(existing?.Id ?? Guid.NewGuid(), ct);
        ((IObservable<AggregateResult<IGarminGateway, IGarminGatewayAnemicModel>>)aggregate).Subscribe(_observer);
        var cfg = r.Config is null ? null! : SyncConfig.CreateInstance(r.Config.Metrics, r.Config.WindowDays);
        var result = aggregate.Sync(cfg, AggregateCommandFactory.Create("Sync"));
        // BE-178: троттлинг — до события и до обращения к Garmin. Доменный валидатор вернул rate_limited;
        // публикуемого события нет (BusAdapter завершит команду без публикации), поэтому ответ клиенту —
        // типизированная ошибка Application → 429 + Retry-After (контракт 07 §5).
        if (result.ErrorMessage() == "job_running")
            throw new RateLimitExceededException("Предыдущая синхронизация Garmin ещё выполняется.", 30);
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
