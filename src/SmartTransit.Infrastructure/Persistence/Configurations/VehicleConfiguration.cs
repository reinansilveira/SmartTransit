using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Vehicles;

namespace SmartTransit.Infrastructure.Persistence.Configurations;

internal sealed class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.ToTable("vehicles");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Prefix).HasMaxLength(32).IsRequired();
        builder.Property(v => v.Model).HasMaxLength(100).IsRequired();
        builder.Property(v => v.ExternalId).HasMaxLength(64);
        builder.HasIndex(v => v.Prefix).IsUnique();
        builder.HasIndex(v => v.ExternalId).IsUnique().HasFilter("external_id IS NOT NULL");

        builder.HasOne<Line>().WithMany().HasForeignKey(v => v.LineId).OnDelete(DeleteBehavior.SetNull);
    }
}
