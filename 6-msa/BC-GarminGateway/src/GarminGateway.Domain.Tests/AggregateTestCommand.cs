using DigiTFactory.Libraries.SeedWorks.Events;

internal static class AggregateTestCommand
{
    private static long _version = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    public static CommandToAggregate Create(string commandName, long? version = null)
        => CommandToAggregate.Commit(Guid.NewGuid(), commandName, "test", version ?? Interlocked.Increment(ref _version));
}
