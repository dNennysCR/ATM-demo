namespace ATM.Api.Infrastructure.Idempotency;

public interface IIdempotencyCache
{
    void Set(string key, (int StatusCode, string Body) response);
    (int StatusCode, string Body)? Get(string key);
}
