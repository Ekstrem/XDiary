namespace XDiary.Contracts;

/// <summary>Запрошенный ресурс не существует; доменная операция не начиналась. На HTTP-границе отображается в 404.</summary>
public sealed class ResourceNotFoundException : Exception
{
    public ResourceNotFoundException(string message) : base(message) { }
}
