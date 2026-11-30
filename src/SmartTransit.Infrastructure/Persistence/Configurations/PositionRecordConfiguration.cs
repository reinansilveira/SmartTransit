using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SmartTransit.Infrastructure.Persistence.Configurations;

internal sealed class PositionRecordConfiguration : IEntityTypeConfiguration<PositionRecord>
{
    public const string Table = "vehicle_positions";

    public void Configure(EntityTypeBuilder<PositionRecord> builder)
    {
        builder.ToTable(Table);
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).UseIdentityAlwaysColumn();

        builder.HasIndex(p => new { p.VehicleId, p.RecordedAt }).IsDescending(false, true);
        builder.HasIndex(p => new { p.LineId, p.RecordedAt });
        builder.HasIndex(p => p.RecordedAt).HasMethod("brin");
    }
}
