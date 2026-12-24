using System;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Extensions.Caching.Distributed;
using MySqlConnector;

/// <summary>
/// A simple MySQL-backed IDistributedCache.
/// Stores session data in the `distributed_cache` table so sessions
/// survive IIS app pool recycles on shared hosting (Plesk, etc.).
/// </summary>
public class YekaCleaningMySqlCache : IDistributedCache
{
    private readonly string _cs;
    private long _lastCleanupTicks = 0;

    public YekaCleaningMySqlCache(string connectionString)
        => _cs = connectionString;

    private bool ShouldCleanup()
    {
        var now = DateTime.UtcNow.Ticks;
        var prev = Interlocked.Read(ref _lastCleanupTicks);
        if (now - prev > TimeSpan.FromMinutes(5).Ticks)
        {
            return Interlocked.CompareExchange(ref _lastCleanupTicks, now, prev) == prev;
        }
        return false;
    }

    private MySqlConnection Open()
    {
        var db = new MySqlConnection(_cs);
        db.Open();
        return db;
    }

    public byte[]? Get(string key)
    {
        try
        {
            using var db = Open();
            if (ShouldCleanup())
                db.Execute("DELETE FROM distributed_cache WHERE ExpiresAtTime <= NOW()");
            return db.QueryFirstOrDefault<byte[]>(
                "SELECT Value FROM distributed_cache WHERE Id=@id AND ExpiresAtTime > NOW()",
                new { id = key });
        }
        catch { return null; }
    }

    public async Task<byte[]?> GetAsync(string key, CancellationToken token = default)
    {
        try
        {
            using var db = new MySqlConnection(_cs);
            await db.OpenAsync(token);
            if (ShouldCleanup())
                await db.ExecuteAsync("DELETE FROM distributed_cache WHERE ExpiresAtTime <= NOW()");
            return await db.QueryFirstOrDefaultAsync<byte[]>(
                "SELECT Value FROM distributed_cache WHERE Id=@id AND ExpiresAtTime > NOW()",
                new { id = key });
        }
        catch { return null; }
    }

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
    {
        try
        {
            var expiry = GetExpiry(options);
            long? sliding = options.SlidingExpiration.HasValue
                ? (long)options.SlidingExpiration.Value.TotalSeconds : null;

            using var db = Open();
            db.Execute(@"
                INSERT INTO distributed_cache (Id, Value, ExpiresAtTime, SlidingExpirationInSeconds, AbsoluteExpiration)
                VALUES (@id, @val, @exp, @slide, @abs)
                ON DUPLICATE KEY UPDATE
                    Value = @val,
                    ExpiresAtTime = @exp,
                    SlidingExpirationInSeconds = @slide,
                    AbsoluteExpiration = @abs",
                new { id = key, val = value, exp = expiry,
                      slide = sliding, abs = options.AbsoluteExpiration });
        }
        catch { }
    }

    public async Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options,
        CancellationToken token = default)
    {
        try
        {
            var expiry = GetExpiry(options);
            long? sliding = options.SlidingExpiration.HasValue
                ? (long)options.SlidingExpiration.Value.TotalSeconds : null;

            using var db = new MySqlConnection(_cs);
            await db.OpenAsync(token);
            await db.ExecuteAsync(@"
                INSERT INTO distributed_cache (Id, Value, ExpiresAtTime, SlidingExpirationInSeconds, AbsoluteExpiration)
                VALUES (@id, @val, @exp, @slide, @abs)
                ON DUPLICATE KEY UPDATE
                    Value = @val,
                    ExpiresAtTime = @exp,
                    SlidingExpirationInSeconds = @slide,
                    AbsoluteExpiration = @abs",
                new { id = key, val = value, exp = expiry,
                      slide = sliding, abs = options.AbsoluteExpiration });
        }
        catch { }
    }

    public void Refresh(string key)
    {
        try
        {
            using var db = Open();
            // Extend expiry if sliding expiration is set
            db.Execute(@"
                UPDATE distributed_cache
                SET ExpiresAtTime = DATE_ADD(NOW(), INTERVAL SlidingExpirationInSeconds SECOND)
                WHERE Id = @id
                  AND SlidingExpirationInSeconds IS NOT NULL
                  AND (AbsoluteExpiration IS NULL OR DATE_ADD(NOW(), INTERVAL SlidingExpirationInSeconds SECOND) < AbsoluteExpiration)",
                new { id = key });
        }
        catch { }
    }

    public async Task RefreshAsync(string key, CancellationToken token = default)
    {
        try
        {
            using var db = new MySqlConnection(_cs);
            await db.OpenAsync(token);
            await db.ExecuteAsync(@"
                UPDATE distributed_cache
                SET ExpiresAtTime = DATE_ADD(NOW(), INTERVAL SlidingExpirationInSeconds SECOND)
                WHERE Id = @id
                  AND SlidingExpirationInSeconds IS NOT NULL
                  AND (AbsoluteExpiration IS NULL OR DATE_ADD(NOW(), INTERVAL SlidingExpirationInSeconds SECOND) < AbsoluteExpiration)",
                new { id = key });
        }
        catch { }
    }

    public void Remove(string key)
    {
        try
        {
            using var db = Open();
            db.Execute("DELETE FROM distributed_cache WHERE Id=@id", new { id = key });
        }
        catch { }
    }

    public async Task RemoveAsync(string key, CancellationToken token = default)
    {
        try
        {
            using var db = new MySqlConnection(_cs);
            await db.OpenAsync(token);
            await db.ExecuteAsync("DELETE FROM distributed_cache WHERE Id=@id", new { id = key });
        }
        catch { }
    }

    private static DateTime GetExpiry(DistributedCacheEntryOptions options)
    {
        if (options.AbsoluteExpiration.HasValue)
            return options.AbsoluteExpiration.Value.UtcDateTime;
        if (options.AbsoluteExpirationRelativeToNow.HasValue)
            return DateTime.UtcNow.Add(options.AbsoluteExpirationRelativeToNow.Value);
        if (options.SlidingExpiration.HasValue)
            return DateTime.UtcNow.Add(options.SlidingExpiration.Value);
        // Default: 8 hours
        return DateTime.UtcNow.AddHours(8);
    }
}
