namespace ATM.Api.Infrastructure.Idempotency;

using System.Text;

public class IdempotencyResponseMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<IdempotencyResponseMiddleware> _logger;

    public IdempotencyResponseMiddleware(RequestDelegate next, ILogger<IdempotencyResponseMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext ctx, IIdempotencyCache cache)
    {
        // Only capture responses for POST requests (mutations)
        if (ctx.Request.Method != "POST")
        {
            await _next(ctx);
            return;
        }

        var idempotencyKey = ctx.Request.Headers["X-Idempotency-Key"].ToString();

        if (string.IsNullOrEmpty(idempotencyKey))
        {
            await _next(ctx);
            return;
        }

        // Check for cached response first
        if (cache.Get(idempotencyKey) is (int statusCode, string body))
        {
            ctx.Response.StatusCode = statusCode;
            ctx.Response.ContentType = "application/json";
            await ctx.Response.WriteAsync(body);
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("Returning cached response for idempotency key: {IdempotencyKey}", idempotencyKey);
            return;
        }

        // Capture the response body
        var originalBodyStream = ctx.Response.Body;

        using (var memoryStream = new MemoryStream())
        {
            ctx.Response.Body = memoryStream;

            // Execute the endpoint
            await _next(ctx);

            // Read the response body
            memoryStream.Position = 0;
            var responseBody = await new StreamReader(memoryStream).ReadToEndAsync();

            // Cache the response
            cache.Set(idempotencyKey, (ctx.Response.StatusCode, responseBody));

            _logger.LogDebug("Cached response for idempotency key: {IdempotencyKey}", idempotencyKey);

            // Write response back to original stream
            memoryStream.Position = 0;
            await memoryStream.CopyToAsync(originalBodyStream);
        }
    }
}
