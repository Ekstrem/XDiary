namespace XDiary.Contracts;

/// <summary>Превышен лимит запросов; доменной операции и события нет. На HTTP-границе отображается в 429.</summary>
public sealed class RateLimitExceededException : Exception
{
    public RateLimitExceededException(string message) : base(message) { }

    /// <summary>
    /// BE-178: сколько секунд клиенту ждать до повтора. Если задано — на HTTP-границе добавляется
    /// заголовок <c>Retry-After</c> (RFC 9110 §10.2.3). Конструктор без значения сохранён: существующие
    /// вызовы получают ровно прежний ответ 429 без заголовка.
    /// </summary>
    public RateLimitExceededException(string message, int retryAfterSeconds) : base(message)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(retryAfterSeconds);
        RetryAfterSeconds = retryAfterSeconds;
    }

    /// <summary>Секунд до повтора; <c>null</c> — заголовок <c>Retry-After</c> не требуется.</summary>
    public int? RetryAfterSeconds { get; }
}
