namespace XDiary.Contracts;

using Microsoft.AspNetCore.Builder;

/// <summary>QG-024/DR 02.12: ранние Application-ошибки идут по типам и HTTP-статусам, не через AggregateResult.</summary>
public static class RequestErrorExtensions
{
    public static IApplicationBuilder UseXdiaryRequestErrors(this IApplicationBuilder app)
        => app.UseMiddleware<RequestErrorMiddleware>();
}
