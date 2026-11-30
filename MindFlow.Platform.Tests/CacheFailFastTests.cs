using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Mindflow_backend.Shared.Infrastructure.Caching;
using Xunit;

namespace MindFlow.Platform.Tests;

public class CacheFailFastTests
{
    [Fact]
    public void ShortTimeoutsReplaceTheDefaultFiveSeconds()
    {
        var options = RedisConnectionOptions.TryBuild("localhost:6379");

        Assert.NotNull(options);
        Assert.Equal(1500, options!.ConnectTimeout);
        Assert.Equal(1500, options.SyncTimeout);
        Assert.Equal(1500, options.AsyncTimeout);
    }

    [Fact]
    public void ConnectionDetailsOfTheOriginalStringAreKept()
    {
        var options = RedisConnectionOptions.TryBuild("redis.example.com:6380,password=secret,ssl=true");

        Assert.NotNull(options);
        Assert.Single(options!.EndPoints);
        Assert.Equal("secret", options.Password);
        Assert.True(options.Ssl);
    }

    [Fact]
    public void CommandsFailImmediatelyWhileRedisIsDisconnectedAndTheStartDoesNotAbort()
    {
        var options = RedisConnectionOptions.TryBuild("localhost:6379");

        Assert.NotNull(options);
        Assert.False(options!.AbortOnConnectFail);
        Assert.False(options.BacklogPolicy.QueueWhileDisconnected);
    }

    [Fact]
    public void AnExplicitSmallerTimeoutIsNeverRaised()
    {
        var options = RedisConnectionOptions.TryBuild("localhost:6379,connectTimeout=800,syncTimeout=900");

        Assert.NotNull(options);
        Assert.Equal(800, options!.ConnectTimeout);
        Assert.Equal(900, options.SyncTimeout);
        Assert.True(options.AsyncTimeout <= 900, "the async timeout follows the sync one");
    }

    [Fact]
    public void AStringThatCannotBeParsedGivesNothingSoTheOriginalBehaviorRemains()
    {
        Assert.Null(RedisConnectionOptions.TryBuild("localhost:notaport,unknown=1"));
    }

    /// <summary>A distributed cache whose every operation times out, like an unreachable Redis.</summary>
    private sealed class UnreachableCache : IDistributedCache
    {
        public byte[]? Get(string key) => throw new TimeoutException();
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => throw new TimeoutException();
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw new TimeoutException();
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) => throw new TimeoutException();
        public void Refresh(string key) => throw new TimeoutException();
        public Task RefreshAsync(string key, CancellationToken token = default) => throw new TimeoutException();
        public void Remove(string key) => throw new TimeoutException();
        public Task RemoveAsync(string key, CancellationToken token = default) => throw new TimeoutException();
    }

    [Fact]
    public async Task ACacheFailureNeverBecomesARequestError()
    {
        var cache = new RedisCacheService(new UnreachableCache(), NullLogger<RedisCacheService>.Instance);

        var read = await cache.GetAsync<List<string>>("habits:1");
        await cache.SetAsync("habits:1", new List<string> { "Leer" }, TimeSpan.FromMinutes(2));
        await cache.RemoveAsync("habits:1");

        Assert.Null(read);
    }
}
