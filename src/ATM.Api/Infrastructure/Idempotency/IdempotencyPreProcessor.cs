namespace ATM.Api.Infrastructure.Idempotency;

public class IdempotencyPreProcessor
{
    private readonly IIdempotencyCache _cache;

    public IdempotencyPreProcessor(IIdempotencyCache cache) => _cache = cache;

    public bool TryGetCachedResponse(string? idempotencyKey, out (int StatusCode, string Body) response)
    {
        response = default;

        if (string.IsNullOrEmpty(idempotencyKey))
            return false;

        var cached = _cache.Get(idempotencyKey);
        if (cached.HasValue)
        {
            response = cached.Value;
            return true;
        }

        return false;
    }
}
