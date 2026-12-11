using System.Collections.Concurrent;
using AdoNetDataService.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AdoNetDataService.Services;

public sealed class ProductCache(IMemoryCache cache, IOptions<CacheOptions> options)
{
    private readonly ConcurrentDictionary<string, byte> _pageKeys = new();
    private readonly CacheOptions _options = options.Value;

    public IReadOnlyList<Product> GetPage(int page, int pageSize, Func<IReadOnlyList<Product>> load)
    {
        var key = $"products:page:{page}:size:{pageSize}";
        _pageKeys.TryAdd(key, 0);
        return cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(Math.Max(1, _options.ProductListSeconds));
            return load();
        })!;
    }

    public async Task<Product?> GetProductAsync(int id, Func<Task<Product?>> load)
    {
        var key = ProductKey(id);
        return await cache.GetOrCreateAsync(key, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(Math.Max(1, _options.ProductByIdSeconds));
            return await load();
        });
    }

    public void Invalidate(int id)
    {
        cache.Remove(ProductKey(id));
        foreach (var key in _pageKeys.Keys)
            cache.Remove(key);
        _pageKeys.Clear();
    }

    private static string ProductKey(int id) => $"products:id:{id}";
}
