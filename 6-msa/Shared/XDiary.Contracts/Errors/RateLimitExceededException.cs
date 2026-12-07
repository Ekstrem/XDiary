namespace XDiary.Contracts;

/// <summary>Превышен лимит запросов; доменной операции и события нет. На HTTP-границе отображается в 429.</summary>
public sealed class RateLimitExceededException : Exception
{
    public RateLimitExceededException(string message) : base(message) { }
}
