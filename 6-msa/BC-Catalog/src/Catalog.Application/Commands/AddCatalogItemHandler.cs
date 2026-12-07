namespace Catalog.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using MediatR;
using Catalog.Domain;
using Catalog.Domain.Abstraction;
using XDiary.Contracts;

public sealed class AddCatalogItemHandler : IRequestHandler<AddCatalogItemCommand, AggregateResult<ICatalog, ICatalogAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<ICatalog, ICatalogAggregate> _provider;
    private readonly IObserver<AggregateResult<ICatalog, ICatalogAnemicModel>> _observer;
    private readonly IActorProvider _actor;
    public AddCatalogItemHandler(IAggregateProvider<ICatalog, ICatalogAggregate> provider, IObserver<AggregateResult<ICatalog, ICatalogAnemicModel>> observer, IActorProvider actor) { _provider = provider; _observer = observer; _actor = actor; }
    public async Task<AggregateResult<ICatalog, ICatalogAnemicModel>> Handle(AddCatalogItemCommand r, CancellationToken ct)
    {
        var id = r.Id ?? Guid.NewGuid();
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<ICatalog, ICatalogAggregate>)_provider).GetAggregateWithCompletionAsync(id, ct);
        ((IObservable<AggregateResult<ICatalog, ICatalogAnemicModel>>)aggregate).Subscribe(_observer);
        var result = aggregate.AddItem(r.Kind, r.Name, _actor.ClientId, AggregateCommandFactory.Create("AddItem"));
        await completion;
        return result;
    }
}
