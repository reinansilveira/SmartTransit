using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SmartTransit.Infrastructure.Persistence.Configurations;

internal sealed class PositionRecordConfiguration : IEntityTypeConfiguration<PositionRecord>
{
    public const string Table = "vehicle_positions";

    public void Configure(EntityTypeBuilder<PositionRecord> builder)
    {
        // Sem FK para vehicles de propósito: é um log append-only de alto volume,
        // e a FK custaria uma checagem por linha inserida.
        builder.ToTable(Table);
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).UseIdentityAlwaysColumn();

        // Histórico de um veículo e velocidade média da linha.
        builder.HasIndex(p => new { p.VehicleId, p.RecordedAt }).IsDescending(false, true);
        builder.HasIndex(p => new { p.LineId, p.RecordedAt });
    }
}
