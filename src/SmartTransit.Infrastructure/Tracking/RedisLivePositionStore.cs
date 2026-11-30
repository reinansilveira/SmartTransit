using System.Globalization;
using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;
using StackExchange.Redis;

namespace SmartTransit.Infrastructure.Tracking;

/// <summary>
/// Última posição de cada veículo no Redis:
/// hash com o JSON da posição, hash com o horário (para descartar leituras fora de ordem),
/// sorted set geográfico (GEOSEARCH) e um set de veículos por linha.
/// </summary>
internal sealed class RedisLivePositionStore(IConnectionMultiplexer redis) : ILivePositionStore
{
    private const string LastKey = "st:pos:last";
    private const string TimestampKey = "st:pos:ts";
    private const string GeoKey = "st:pos:geo";
    private const string VehicleLineKey = "st:pos:vline";
    private const string LineKeyPrefix = "st:pos:line:";

    // Atômico no servidor: só grava se a leitura for mais nova que a guardada e mantém os índices coerentes.
    private const string UpsertScript = """
        local accepted = {}
        for i = 1, #ARGV, 6 do
          local id, ts, json, lon, lat, line = ARGV[i], tonumber(ARGV[i+1]), ARGV[i+2], ARGV[i+3], ARGV[i+4], ARGV[i+5]
          local current = tonumber(redis.call('HGET', KEYS[2], id) or '0')
          if ts > current then
            redis.call('HSET', KEYS[1], id, json)
            redis.call('HSET', KEYS[2], id, ts)
            redis.call('GEOADD', KEYS[3], lon, lat, id)
            local old = redis.call('HGET', KEYS[4], id)
            if old and old ~= line then redis.call('SREM', ARGV_PREFIX .. old, id) end
            if line ~= '' then
              redis.call('SADD', ARGV_PREFIX .. line, id)
              redis.call('HSET', KEYS[4], id, line)
            else
              redis.call('HDEL', KEYS[4], id)
            end
            accepted[#accepted + 1] = id
          end
        end
        return accepted
        """;

    private static readonly RedisKey[] Keys = [LastKey, TimestampKey, GeoKey, VehicleLineKey];
    private static readonly string Script = UpsertScript.Replace("ARGV_PREFIX", $"'{LineKeyPrefix}'", StringComparison.Ordinal);

    private IDatabase Db => redis.GetDatabase();

    public async Task<IReadOnlyList<VehiclePosition>> UpsertAsync(IReadOnlyCollection<VehiclePosition> positions,
        CancellationToken ct = default)
    {
        if (positions.Count == 0)
            return [];

        var args = new List<RedisValue>(positions.Count * 6);
        foreach (var p in positions)
        {
            args.Add(p.VehicleId);
            args.Add(p.RecordedAt.ToUnixTimeMilliseconds());
            args.Add(LivePositionSnapshot.Serialize(p));
            args.Add(p.Location.Longitude.ToString("R", CultureInfo.InvariantCulture));
            args.Add(p.Location.Latitude.ToString("R", CultureInfo.InvariantCulture));
            args.Add(p.LineId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
        }

        var result = (RedisResult[])(await Db.ScriptEvaluateAsync(Script, Keys, [.. args]))!;
        var acceptedIds = result.Select(r => (long)r).ToHashSet();
        return positions.Where(p => acceptedIds.Contains(p.VehicleId)).ToList();
    }

    public async Task<VehiclePosition?> GetAsync(long vehicleId, CancellationToken ct = default) =>
        LivePositionSnapshot.Deserialize(await Db.HashGetAsync(LastKey, vehicleId));

    public async Task<IReadOnlyList<VehiclePosition>> GetByLineAsync(long lineId, CancellationToken ct = default)
    {
        var ids = await Db.SetMembersAsync(LineKeyPrefix + lineId.ToString(CultureInfo.InvariantCulture));
        return await GetManyAsync(ids);
    }

    public async Task<IReadOnlyList<VehicleNearby>> GetNearbyAsync(GeoCoordinate center, double radiusMeters, int limit,
        CancellationToken ct = default)
    {
        var found = await Db.GeoSearchAsync(GeoKey, center.Longitude, center.Latitude,
            new GeoSearchCircle(radiusMeters, GeoUnit.Meters), limit, demandClosest: true, Order.Ascending,
            GeoRadiusOptions.WithDistance);

        var positions = await GetManyAsync(found.Select(f => f.Member).ToArray());
        var distances = found.ToDictionary(f => (long)f.Member, f => f.Distance ?? 0);
        return positions.Select(p => new VehicleNearby(p, distances[p.VehicleId])).OrderBy(n => n.DistanceMeters).ToList();
    }

    private async Task<IReadOnlyList<VehiclePosition>> GetManyAsync(RedisValue[] ids)
    {
        if (ids.Length == 0)
            return [];

        var values = await Db.HashGetAsync(LastKey, ids);
        return values.Select(v => LivePositionSnapshot.Deserialize(v)).OfType<VehiclePosition>().ToList();
    }
}
