using StackExchange.Redis;

namespace Mindflow_backend.Shared.Infrastructure.Caching;

/// <summary>
///     Redis options with short timeouts. The cache is only an optimization (see
///     <see cref="RedisCacheService" />, which already ignores its errors), so when Redis is slow or
///     unreachable the request must go to the database right away instead of waiting the library's
///     default 5 seconds for every cache read, write and invalidation.
/// </summary>
public static class RedisConnectionOptions
{
    public const int TimeoutMilliseconds = 1500;

    /// <summary>
    ///     Parses the connection string and applies the short timeouts, never raising an explicit
    ///     smaller timeout. Commands fail immediately while Redis is disconnected and the connection
    ///     recovers by itself when it comes back. Returns null when the string cannot be parsed, so the
    ///     caller keeps the original behavior.
    /// </summary>
    public static ConfigurationOptions? TryBuild(string connectionString)
    {
        try
        {
            var options = ConfigurationOptions.Parse(connectionString);
            options.AbortOnConnectFail = false;
            options.ConnectTimeout = Math.Min(options.ConnectTimeout, TimeoutMilliseconds);
            options.SyncTimeout = Math.Min(options.SyncTimeout, TimeoutMilliseconds);
            options.AsyncTimeout = Math.Min(options.AsyncTimeout, TimeoutMilliseconds);
            options.BacklogPolicy = BacklogPolicy.FailFast;
            return options;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
