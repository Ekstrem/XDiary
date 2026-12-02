namespace Catalog.Application.Commands;
using DigiTFactory.Libraries.SeedWorks.Result;
using DigiTFactory.Libraries.SeedWorks.TacticalPatterns;
using MediatR;
using Catalog.Domain;
using Catalog.Domain.Abstraction;
using XDiary.Contracts;

public sealed class RestoreCatalogItemHandler : IRequestHandler<RestoreCatalogItemCommand, AggregateResult<ICatalog, ICatalogAnemicModel>>, ICommandHandler
{
    private readonly IAggregateProvider<ICatalog, ICatalogAggregate> _provider;
    private readonly IObserver<AggregateResult<ICatalog, ICatalogAnemicModel>> _observer;
    public RestoreCatalogItemHandler(IAggregateProvider<ICatalog, ICatalogAggregate> provider, IObserver<AggregateResult<ICatalog, ICatalogAnemicModel>> observer) { _provider = provider; _observer = observer; }
    public async Task<AggregateResult<ICatalog, ICatalogAnemicModel>> Handle(RestoreCatalogItemCommand r, CancellationToken ct)
    {
        var (aggregate, completion) = await ((IAggregateProviderWithCompletion<ICatalog, ICatalogAggregate>)_provider).GetAggregateWithCompletionAsync(r.AggregateId, ct);
        ((IObservable<AggregateResult<ICatalog, ICatalogAnemicModel>>)aggregate).Subscribe(_observer);
        if (aggregate.Root is null) throw new ResourceNotFoundException("Catalog item not found.");
        var result = aggregate.Restore(AggregateCommandFactory.Create("Restore"));
        await completion;
        return result;
    }
}
