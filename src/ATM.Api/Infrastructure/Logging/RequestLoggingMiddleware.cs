namespace ATM.Api.Infrastructure.Logging;

using System.Diagnostics;

public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        var stopwatch = Stopwatch.StartNew();
        var requestId = ctx.TraceIdentifier;

        _logger.LogInformation(
            "Request started: {RequestId} {Method} {Path}",
            requestId, ctx.Request.Method, ctx.Request.Path);

        try
        {
            await _next(ctx);
            stopwatch.Stop();

            _logger.LogInformation(
                "Request completed: {RequestId} {Method} {Path} - {StatusCode} - {ElapsedMilliseconds}ms",
                requestId, ctx.Request.Method, ctx.Request.Path, ctx.Response.StatusCode, stopwatch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(
                ex,
                "Request failed: {RequestId} {Method} {Path} - {ElapsedMilliseconds}ms",
                requestId, ctx.Request.Method, ctx.Request.Path, stopwatch.ElapsedMilliseconds);
            throw;
        }
    }
}
