namespace XDiary.Contracts;

/// <summary>Входная ошибка Application/API до начала доменной операции; на HTTP-границе отображается в 400.</summary>
public sealed class RequestValidationException : Exception
{
    public RequestValidationException(string message) : base(message) { }
}
