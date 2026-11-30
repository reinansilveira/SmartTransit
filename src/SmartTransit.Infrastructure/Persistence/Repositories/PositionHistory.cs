using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;
using SmartTransit.Infrastructure.Persistence.Configurations;

namespace SmartTransit.Infrastructure.Persistence.Repositories;

internal sealed class PositionHistory(SmartTransitDbContext db) : IPositionHistory
{
    private const double MovingSpeedKmh = 3;

    public async Task AppendAsync(IReadOnlyCollection<VehiclePosition> positions, CancellationToken ct = default)
    {
        if (positions.Count == 0)
            return;

        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var mustClose = connection.State != System.Data.ConnectionState.Open;
        if (mustClose)
            await connection.OpenAsync(ct);

        try
        {
            await using var writer = await connection.BeginBinaryImportAsync(
                $"COPY {PositionRecordConfiguration.Table} (vehicle_id, line_id, latitude, longitude, speed_kmh, heading, recorded_at, received_at) FROM STDIN (FORMAT BINARY)",
                ct);

            foreach (var p in positions)
            {
                await writer.StartRowAsync(ct);
                await writer.WriteAsync(p.VehicleId, NpgsqlDbType.Bigint, ct);
                await WriteNullableAsync(writer, p.LineId, NpgsqlDbType.Bigint, ct);
                await writer.WriteAsync(p.Location.Latitude, NpgsqlDbType.Double, ct);
                await writer.WriteAsync(p.Location.Longitude, NpgsqlDbType.Double, ct);
                await writer.WriteAsync(p.SpeedKmh, NpgsqlDbType.Double, ct);
                await WriteNullableAsync(writer, p.Heading, NpgsqlDbType.Double, ct);
                await writer.WriteAsync(p.RecordedAt.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
                await writer.WriteAsync(p.ReceivedAt.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
            }

            await writer.CompleteAsync(ct);
        }
        finally
        {
            if (mustClose)
                await connection.CloseAsync();
        }
    }

    public async Task<IReadOnlyList<VehiclePosition>> GetAsync(long vehicleId, DateTimeOffset from, DateTimeOffset to,
        int limit, CancellationToken ct = default)
    {
        var rows = await db.Positions.AsNoTracking()
            .Where(p => p.VehicleId == vehicleId && p.RecordedAt >= from && p.RecordedAt <= to)
            .OrderByDescending(p => p.RecordedAt)
            .Take(limit)
            .ToListAsync(ct);

        return rows
            .Select(r => VehiclePosition.Restore(r.VehicleId, r.LineId, new GeoCoordinate(r.Latitude, r.Longitude),
                r.SpeedKmh, r.Heading, r.RecordedAt, r.ReceivedAt))
            .ToList();
    }

    public Task<double?> GetAverageSpeedKmhAsync(long lineId, DateTimeOffset since, CancellationToken ct = default) =>
        db.Positions.AsNoTracking()
            .Where(p => p.LineId == lineId && p.RecordedAt >= since && p.SpeedKmh >= MovingSpeedKmh)
            .AverageAsync(p => (double?)p.SpeedKmh, ct);

    public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct = default) =>
        db.Positions.Where(p => p.RecordedAt < cutoff).ExecuteDeleteAsync(ct);

    private static Task WriteNullableAsync<T>(NpgsqlBinaryImporter writer, T? value, NpgsqlDbType type,
        CancellationToken ct) where T : struct =>
        value is null ? writer.WriteNullAsync(ct) : writer.WriteAsync(value.Value, type, ct);
}
