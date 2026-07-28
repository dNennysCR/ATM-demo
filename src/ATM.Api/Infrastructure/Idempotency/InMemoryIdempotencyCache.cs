namespace ATM.Api.Infrastructure.Idempotency;

using Microsoft.Extensions.Caching.Memory;

public class InMemoryIdempotencyCache : IIdempotencyCache
{
    private readonly IMemoryCache _cache;
    private const int ExpirationMinutes = 60;
    private const int MaxCacheSize = 10000;

    public InMemoryIdempotencyCache()
    {
        var options = new MemoryCacheOptions
        {
            SizeLimit = MaxCacheSize
        };
        _cache = new MemoryCache(options);
    }

    public void Set(string key, (int StatusCode, string Body) response)
    {
        var cacheOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(ExpirationMinutes))
            .SetSize(1);

        _cache.Set(key, response, cacheOptions);
    }

    public (int StatusCode, string Body)? Get(string key)
    {
        return _cache.TryGetValue(key, out (int StatusCode, string Body)? value) ? value : null;
    }
}
