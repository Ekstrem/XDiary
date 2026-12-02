using DigiTFactory.Libraries.SeedWorks.Events;

namespace Catalog.IntegrationTests;

internal static class AggregateTestCommands
{
    private static long _version = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public static CommandToAggregate Create(string commandName)
        => CommandToAggregate.Commit(Guid.NewGuid(), commandName, "test", Interlocked.Increment(ref _version));
}
