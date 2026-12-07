namespace XDiary.Contracts;

using Microsoft.AspNetCore.Http;

/// <summary>Единый mapping типизированных ошибок Application в HTTP, без AggregateResult и доменных событий.</summary>
public sealed class RequestErrorMiddleware
{
    private readonly RequestDelegate _next;

    public RequestErrorMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (RequestValidationException error) when (!context.Response.HasStarted)
        {
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, error.Message);
        }
        catch (ResourceNotFoundException error) when (!context.Response.HasStarted)
        {
            await WriteErrorAsync(context, StatusCodes.Status404NotFound, error.Message);
        }
        catch (RateLimitExceededException error) when (!context.Response.HasStarted)
        {
            await WriteErrorAsync(context, StatusCodes.Status429TooManyRequests, error.Message);
        }
    }

    private static Task WriteErrorAsync(HttpContext context, int statusCode, string message)
    {
        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(new { error = message });
    }
}
