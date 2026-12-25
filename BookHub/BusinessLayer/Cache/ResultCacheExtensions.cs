using LanguageExt.Common;
using Microsoft.Extensions.Caching.Memory;

namespace BusinessLayer.Cache;

public static class ResultCacheExtensions
{
    /// <summary>
    /// Caches only successful results. A cached failure would hide an entity that is created a moment later.
    /// </summary>
    public static async Task<Result<T>> GetOrCreateResultAsync<T>(
        this IMemoryCache cache, string key, TimeSpan expiration, Func<Task<Result<T>>> load)
    {
        if (cache.TryGetValue(key, out Result<T> cached))
            return cached;

        var result = await load();
        if (result.IsSuccess)
            cache.Set(key, result, expiration);
        return result;
    }
}
