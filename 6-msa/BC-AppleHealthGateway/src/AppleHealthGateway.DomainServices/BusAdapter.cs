namespace AppleHealthGateway.DomainServices;

using DigiTFactory.Libraries.SeedWorks.Events;
using DigiTFactory.Libraries.SeedWorks.Result;
using AppleHealthGateway.Domain;
using AppleHealthGateway.Domain.Abstraction;
using XDiary.Contracts;

/// <summary>BE-145: только PublishAsync; scoped completion завершается на durable-publish, не на проекции MV.</summary>
public sealed class BusAdapter : IObserver<AggregateResult<IAppleHealthGateway, IAppleHealthGatewayAnemicModel>>
{
    private readonly IEventBus _bus;
    private readonly AggregateCompletion _completion;
    public BusAdapter(IEventBus bus, AggregateCompletion completion)
    {
        _bus = bus;
        _completion = completion;
    }

    public void OnNext(AggregateResult<IAppleHealthGateway, IAppleHealthGatewayAnemicModel> result)
    {
        if (result is not IPublishableAggregateResult<IAppleHealthGateway, IAppleHealthGatewayAnemicModel> publishable)
        {
            _completion.Succeed(); // Exception: события нет — команда не должна зависнуть
            return;
        }
        try
        {
            DependencyMetrics.EventPublishStarted(publishable.Event);
            _ = _bus.PublishAsync(publishable.Event).ContinueWith(t =>
            {
                if (t.IsFaulted)
                {
                    DependencyMetrics.EventPublishFailed(publishable.Event);
                    _completion.Fail(t.Exception!.GetBaseException());
                }
                else
                {
                    DependencyMetrics.EventPublished(publishable.Event);
                    _completion.Succeed();
                }
            }, TaskContinuationOptions.ExecuteSynchronously);
        }
        catch (Exception error)
        {
            DependencyMetrics.EventPublishFailed(publishable.Event);
            _completion.Fail(error);
        }
    }
    public void OnError(Exception error) => _completion.Fail(error);
    public void OnCompleted() { }
}