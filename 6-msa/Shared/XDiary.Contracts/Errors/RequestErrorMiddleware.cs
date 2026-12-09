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
            // BE-178: заголовок Retry-After — только когда лимитер знает, сколько ждать (RFC 9110 §10.2.3).
            // Без значения ответ остаётся ровно прежним: 429 и тело {error}.
            await WriteErrorAsync(context, StatusCodes.Status429TooManyRequests, error.Message, error.RetryAfterSeconds);
        }
    }

    private static Task WriteErrorAsync(HttpContext context, int statusCode, string message, int? retryAfterSeconds = null)
    {
        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        // Ставится ПОСЛЕ Clear(): HttpResponse.Clear() сбрасывает и заголовки, поэтому заголовок,
        // выставленный до него, был бы потерян.
        if (retryAfterSeconds is { } seconds)
        {
            context.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return context.Response.WriteAsJsonAsync(new { error = message });
    }
}
